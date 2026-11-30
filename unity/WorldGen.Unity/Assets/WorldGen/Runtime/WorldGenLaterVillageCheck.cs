using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Threading.Tasks;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;
using WorldGen.Serialization;

public sealed partial class LocalTerrainExplorer
{
    // Native JSON can spell the same binary double differently after reading.
    // Compare the streaming JSON infosets, with exact parsed numeric equality;
    // field names, types, strings, array order and every other value stay strict.
    static bool SameTownJson(string expected,string actual)
    {
        using var a=JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(expected),XmlDictionaryReaderQuotas.Max);
        using var b=JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(actual),XmlDictionaryReaderQuotas.Max);
        bool number=false;
        while(a.Read())
        {
            if(!b.Read()||a.NodeType!=b.NodeType||a.LocalName!=b.LocalName||a.NamespaceURI!=b.NamespaceURI)return false;
            if(a.NodeType==XmlNodeType.Element)
            {
                number=a.GetAttribute("type")=="number";
                int attributes=a.AttributeCount;if(attributes!=b.AttributeCount)return false;
                for(int i=0;i<attributes;i++)
                {a.MoveToAttribute(i);if(b.GetAttribute(a.LocalName,a.NamespaceURI)!=a.Value)return false;}
                a.MoveToElement();
            }
            else if(a.NodeType==XmlNodeType.Text&&number)
            {
                if(a.Value==b.Value)continue;
                bool integers=a.Value.IndexOfAny(new[]{'.','e','E'})<0&&b.Value.IndexOfAny(new[]{'.','e','E'})<0;
                if(integers)
                {
                    // IDs are 64-bit integers, often above double precision.
                    if(!decimal.TryParse(a.Value,NumberStyles.Integer,CultureInfo.InvariantCulture,out var x)||!decimal.TryParse(b.Value,NumberStyles.Integer,CultureInfo.InvariantCulture,out var y)||x!=y)return false;
                }
                else if(double.Parse(a.Value,NumberStyles.Float,CultureInfo.InvariantCulture)!=double.Parse(b.Value,NumberStyles.Float,CultureInfo.InvariantCulture))return false;
            }
            else if(a.Value!=b.Value)return false;
        }
        return !b.Read();
    }
    IEnumerator CheckLaterVillageFlow(LivingGroup group,string output,List<string> report)
    {
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException("MEDIEVAL TOWN "+why);report.Add("PASS "+why);Debug.Log("MEDIEVAL TOWN PASS "+why);}
        Directory.CreateDirectory(output);npcModel??=new NpcModelClient();npcModel.Config.Enabled=false;
        Check(SameTownJson("{\"mass\":28.888992,\"id\":9007199254740993}","{\"mass\":28.888991999999998,\"id\":9007199254740993}")&&!SameTownJson("{\"id\":9007199254740993}","{\"id\":9007199254740992}")&&!SameTownJson("{\"mass\":28.888992}","{\"mass\":28.88}")&&!SameTownJson("{\"a\":1}","{}"),"JSON comparison accepts equivalent double spelling but rejects changed 64-bit IDs, masses and missing fields");
        long band=group.Situation.Band.Id,site=group.Situation.Camp.Id;string historyHash=sourceWorld.Prehistory.Hash;
        Check(group.CampLoaded&&group.Grounded&&group.Situation.Band.People>600&&group.Situation.Band.Residence==ForagerResidence.SettledVillage&&group.Situation.Camp.BuildingEra>0,"The unmodified current regional world supplies a real occupied later town with over 600 people");
        bool priorPaused=paused,priorFreeze=livingBenchmarkFreeze;var priorWeather=TestWeatherOverride;var priorCamera=landscapeReviewCamera;var priorRotation=landscapeReviewRotation;
        var hiddenViewer=humanPlayer?.Root.GetComponentsInChildren<Renderer>(true)??Array.Empty<Renderer>();var viewerEnabled=hiddenViewer.Select(r=>r.enabled).ToArray();
        CampObject[] Homes()=>Camp.Objects.Where(c=>c.NpcGroup==band&&c.NpcSite==site&&c.NpcHousehold!=0&&c.Blueprint?.BuildingEra>0&&PermanentDwellings.Design(c.Blueprint.Design)&&CampBlueprints.Complete(c.Blueprint)).ToArray();
        Vector3 At(V point,float height=0){TerrainHandoff.Coordinates(frame,point,out double x,out double z);return new Vector3((float)(x-originX),(float)VisibleGround(x,z,0)+height,(float)(z-originZ));}
        Vector3 HouseAt(CampObject house,V point)=>BlueprintOrigin(house)+Quaternion.Euler(0,(float)house.Heading,0)*new Vector3((float)point.X,(float)point.Y,(float)point.Z);
        void CheckDrawnSurvey(CampObject building,string label)
        {
            var surveyed=building.Blueprint;
            Check(surveyed?.FloorHeights?.Length==9&&surveyed.FloorHeights.All(double.IsFinite),label+" has an actual finite nine-point footing survey");
            TerrainHandoff.Coordinates(frame,building.Position,out double x,out double z);double angle=building.Heading*Math.PI/180,baseY=VisibleGround(x,z,double.NaN);
            for(int i=0;i<3;i++)for(int j=0;j<3;j++)
            {
                double east=(i-1)*surveyed.WidthM*.5,north=(j-1)*surveyed.DepthM*.5,px=x+east*Math.Cos(angle)+north*Math.Sin(angle),pz=z+north*Math.Cos(angle)-east*Math.Sin(angle);double drawn=VisibleGround(px,pz,double.NaN);
                var point=frame.Position(px,pz);var actual=walkingPatch.Sample(point);
                Check(double.IsFinite(drawn)&&Math.Abs(baseY+surveyed.FloorHeights[i*3+j]-drawn)<.35&&Math.Abs(drawn-frame.SurfaceY(point,actual.ElevationM))<=.35,label+" footing agrees with actual drawn and canonical terrain at survey "+i+","+j);
            }
        }
        string UrbanProof(){var p=UrbanBandRendering(band);return "prepared="+p.Prepared+" admitted="+p.Admitted+" submitted="+p.Submitted+" complete="+p.Complete+"; "+UrbanRenderingDebug;}
        IEnumerator Shot(string name,Vector3 camera,Vector3 focus,double subjectRadius=0,bool requireFar=false,bool simulatePeople=false)
        {
            paused=false;livingBenchmarkFreeze=false;landscapeReviewCamera=camera;landscapeReviewRotation=Quaternion.LookRotation(focus-camera,Vector3.up);
            motion.Place(camera.x+originX,camera.z+originZ,CampFloor(camera.x+originX,camera.z+originZ));motion.Flying=false;UpdateCamera();
            double settle=Time.unscaledTimeAsDouble+.6;while(Time.unscaledTimeAsDouble<settle)yield return null;
            livingBenchmarkFreeze=!simulatePeople;
            double needed=Vector3.Distance(camera,focus)+subjectRadius+64,until=Time.unscaledTimeAsDouble+180,statusAt=0;
            bool ReadyForPhoto()
            {
                var p=UrbanBandRendering(band);return InitialViewReady&&CenterReady&&(view.cullingMask&(1<<30))!=0&&(AllReady||terrainRevealRadius>=needed)&&StreamingFogDistance>=needed&&renderedStreamingFog>=needed&&landMaterial.GetFloat("_FogDistance")>=needed&&p.Complete&&p.Prepared>48&&p.Admitted>48&&(!requireFar||p.Submitted>0);
            }
            while(!ReadyForPhoto()&&Time.unscaledTimeAsDouble<until)
            {
                if(Time.unscaledTimeAsDouble>=statusAt){statusAt=Time.unscaledTimeAsDouble+4;File.WriteAllText(Path.Combine(output,name+"-readiness.txt"),"needed="+needed+" centre="+CenterReady+" initial="+InitialViewReady+" terrain="+terrainRevealRadius+" streamingFog="+StreamingFogDistance+" renderedFog="+renderedStreamingFog+" materialFog="+landMaterial.GetFloat("_FogDistance")+"; "+UrbanProof());}
                yield return null;
            }
            Check(ReadyForPhoto(),"Actual terrain, ordinary fog reveal and completed urban projection cover "+name+(requireFar?" with visible far-house draw submissions":""));
            Check(livingPeople.Count<=96,"The native town actor population stays within its 96-person limit before "+name);
            // A detached street-eye camera follows the physical observer. Hide
            // only that viewer's own model so its scalp cannot fill the lens.
            foreach(var renderer in hiddenViewer)if(renderer!=null)renderer.enabled=false;
            UpdateCamera();DrawUrbanBuildings();Capture(Path.Combine(output,name+".png"));
            File.WriteAllText(Path.Combine(output,name+"-camera.txt"),"camera="+view.transform.localPosition+" focus="+focus+" observer="+motion.X+","+motion.Z+" requiredReveal="+needed+"; "+UrbanProof());
            Debug.Log("MEDIEVAL TOWN IMAGE "+name);
        }
        try
        {
            paused=false;livingBenchmarkFreeze=false;TestWeatherOverride=new WeatherFrame(20,.45,0,0,.15,0,1500,500,10000,1,1,2,0);
            TerrainMapViewport.Degrees(Position,out _,out double longitude);PlayerRules.SetLocalSolarHour(11,longitude);nextDaylightAt=0;SetDaylight(LocalSolarHour,skyYear);
            report.Add("FIXTURE Untouched world-generated town, households, architecture and goods; clear dry weather/local11 only for readable camera receipts. No practice, history, residents, possessions or buildings are injected; no LLM calls or FPS claim.");
            var center=At(group.Anchor);motion.Place(center.x+originX,center.z+originZ,center.y);UpdateCamera();
            double until=Time.unscaledTimeAsDouble+180,status=0;
            while((Homes().Length<6||Homes().Count(h=>campVisuals.TryGetValue(h.Id,out var v)&&v.Root!=null&&v.Root.activeInHierarchy)<6||!InitialViewReady||!UrbanBandRendering(band).Complete||UrbanBandRendering(band).Admitted<=48)&&Time.unscaledTimeAsDouble<until)
            {
                if(Time.unscaledTimeAsDouble>=status){status=Time.unscaledTimeAsDouble+4;File.WriteAllText(Path.Combine(output,"town-load-status.txt"),"homes="+Homes().Length+" visuals="+campVisuals.Count+" people="+livingPeople.Count+" grounded="+group.Grounded+" loaded="+group.CampLoaded+" error="+Error+"; "+UrbanProof());}
                yield return null;
            }
            var homes=Homes();Check(homes.Length>=6&&homes.Count(h=>campVisuals.TryGetValue(h.Id,out var v)&&v.Root!=null&&v.Root.activeInHierarchy)>=6,"At least six complete material-backed household homes have actual active native visuals");
            Check(UrbanBandRendering(band).Complete&&UrbanBandRendering(band).Prepared>48&&UrbanBandRendering(band).Admitted>48,"The real far-house renderer has completed canonical and resident-terrain admission beyond the 48-household detail page");
            Check(homes.All(h=>h.Blueprint.FloorHeights?.Length==9&&h.Blueprint.FloorHeights.All(double.IsFinite)&&h.Blueprint.Footprint!=null),"Actual completed homes have finite nine-point ground surveys and real polygon footprints");
            if(Environment.GetCommandLineArgs().Contains("--worldgen-npc-smithy-check"))
            {
                Check(group.Situation.Camp.IronSmithy,"The untouched town actually practices iron smithing and bellows use");
                var parcel=group.Situation.Camp.StreetLayout.Parcel(1);var work=HumanCampLayout.SmithyWorkOffset(group.Situation.Camp,sourceWorld.Recipe.Seed);
                var near=At(group.Anchor);motion.Place(near.x+originX+parcel.Court.X,near.z+originZ+parcel.Court.Z,CampFloor(near.x+originX+parcel.Court.X,near.z+originZ+parcel.Court.Z));
                landscapeReviewCamera=near+new Vector3((float)work.X,3,(float)work.Z);landscapeReviewRotation=Quaternion.Euler(25,(float)parcel.Heading,0);UpdateCamera();
                CampObject forge=null,cover=null,house=null;HumanActor smithActor=null;until=Time.unscaledTimeAsDouble+180;status=0;
                bool ShopReady()
                {
                    forge=Camp.Objects.FirstOrDefault(c=>c.NpcGroup==band&&c.NpcSite==site&&c.Id.EndsWith("-smithy-hearth",StringComparison.Ordinal));
                    cover=Camp.Objects.FirstOrDefault(c=>c.NpcGroup==band&&c.NpcSite==site&&c.Id.EndsWith("-smithy-canopy",StringComparison.Ordinal));
                    house=Camp.Objects.FirstOrDefault(c=>c.NpcGroup==band&&c.NpcSite==site&&c.NpcHousehold==forge?.NpcHousehold&&c.Blueprint?.BuildingEra>0);
                    smithActor=forge==null?null:NpcSmithAt(forge);
                    return forge?.Copper?.Burning==true&&cover!=null&&house!=null&&smithActor!=null&&campVisuals.TryGetValue(cover.Id,out var visual)&&visual.Root!=null&&visual.Root.activeInHierarchy&&campVisuals.TryGetValue(forge.Id,out var fireVisual)&&fireVisual.Root!=null&&fireVisual.Root.activeInHierarchy;
                }
                string SmithProof()
                {
                    var planned=group.Residents.Members.FirstOrDefault(p=>NpcBelongings.Smith(p,group.Residents));
                    var plannedRoutine=planned==null?null:group.Activities?.FirstOrDefault(a=>a.Person==planned.Id);
                    HumanActor actual=null;if(planned!=null)livingPeople.TryGetValue(planned.Id,out actual);
                    string Hand(PossessionPlace place){var item=actual?.Belongings?.AtHand(place);return item==null?"empty":item.Kind+"/"+item.Id;}
                    string tools=actual?.Belongings==null?"none":string.Join(",",actual.Belongings.Items.Where(p=>p.Kind==PossessionKind.IronHammer||p.Kind==PossessionKind.IronTongs||p.Kind==PossessionKind.HandDrillSet).Select(p=>p.Kind+":"+p.Place+":"+p.Id));
                    string worldTools=planned==null?"none":string.Join(",",Inventory.Items.Where(p=>p.OwnerPerson==planned.Id&&(p.Kind==PossessionKind.IronHammer||p.Kind==PossessionKind.IronTongs||p.Kind==PossessionKind.HandDrillSet)).Select(p=>p.Kind+":"+HumanDistance(NpcWorldItemPosition(p),actual?.Planet??Position).ToString("F2")+":"+p.Id));
                    string obstruction="none";
                    if(actual!=null)
                    {
                        LivingBodyCapsule(actual,actual.Motor.X,actual.Motor.Y,actual.Motor.Z,out var bottom,out var top,out float radius);
                        var toward=new Vector3((float)(actual.NavigationX-actual.Motor.X),0,(float)(actual.NavigationZ-actual.Motor.Z));
                        if(toward.sqrMagnitude>.00001f&&Physics.CapsuleCast(bottom,top,radius,transform.TransformDirection(toward.normalized),out var hit,toward.magnitude+.015f,1<<ScatterSolidLayer,QueryTriggerInteraction.Ignore))
                        {
                            obstruction=hit.collider.name+" parent="+hit.collider.transform.parent?.name+" distance="+hit.distance+" triangle="+hit.triangleIndex+" normal="+hit.normal+" bounds="+hit.collider.bounds;
                            if(hit.collider is MeshCollider meshCollider&&hit.triangleIndex>=0)
                            {
                                var mesh=meshCollider.sharedMesh;var indices=mesh.triangles;var vertices=mesh.vertices;int triangle=hit.triangleIndex*3;
                                if(triangle+2<indices.Length)for(int corner=0;corner<3;corner++)obstruction+=" vertex"+corner+"="+transform.InverseTransformPoint(meshCollider.transform.TransformPoint(vertices[indices[triangle+corner]]));
                            }
                        }
                        var routedHouse=LivingHouse(actual);
                        obstruction+="; routedHouse="+routedHouse?.Id+" design="+routedHouse?.Blueprint?.Design+" gate="+routedHouse?.Blueprint?.GateOpen+" motorY="+actual.Motor.Y+" grounded="+actual.Motor.Grounded+" actualSpeed="+actual.Speed+" yaw="+actual.Yaw+" targetYaw="+actual.TargetYaw+" avoidYaw="+actual.AvoidYaw+" avoidUntil="+actual.AvoidUntil+" age="+actual.SimulationAge;
                        if(routedHouse?.Blueprint?.Footprint!=null)
                        {
                            TerrainHandoff.Coordinates(frame,routedHouse.Position,out double houseX,out double houseZ);
                            obstruction+=" houseCentre="+houseX+","+houseZ+" houseHeading="+routedHouse.Heading+" houseFloor="+(CampFloor(houseX,houseZ)+PermanentDwellings.Floor(routedHouse.Blueprint))+" supportRegistered="+excavations.Any(e=>ReferenceEquals(e.Source,routedHouse))+" supportCount="+excavations.Count+" bodyBottom="+transform.InverseTransformPoint(bottom)+" bodyTop="+transform.InverseTransformPoint(top)+" bodyRadius="+radius;
                        }
                        if(toward.sqrMagnitude>.00001f)
                        {
                            var direction=toward.normalized;double floor=actual.ResidentFloor(actual.Motor.X,actual.Motor.Z);
                            obstruction+=" floor="+floor+" gradeToGoal="+(actual.ResidentFloor(actual.Motor.X+direction.x*.1,actual.Motor.Z+direction.z*.1)-floor)/.1;
                        }
                        obstruction+=" scatterContacts="+string.Join("|",actual.NearbySolids.Where(s=>Math.Pow(actual.Motor.X-s.X,2)+Math.Pow(actual.Motor.Z-s.Z,2)<Math.Pow(s.Radius+.25,2)).Select(s=>s.X+","+s.Z+",r="+s.Radius));
                    }
                    return "forge="+(forge!=null)+" cover="+(cover!=null)+" eligibleWorker="+smithActor?.ResidentId+" temp="+forge?.Copper?.TemperatureC+" burning="+forge?.Copper?.Burning+" charcoal="+forge?.Copper?.CharcoalKg+" iron="+forge?.Copper?.Later?.IronKg+" forged="+forge?.Copper?.Later?.IronRecoveredKg+" forgeWork="+forge?.Copper?.Later?.ForgeSeconds+
                        "\nplanned="+planned?.Id+" name="+planned?.Name+" plannedRole="+plannedRoutine?.Role+" admitted="+(actual!=null)+" actorCount="+livingPeople.Count+" actualRole="+actual?.Routine?.Role+" activity="+actual?.CurrentActivity+" task="+actual?.TaskDetail+" health="+actual?.Health+
                        "\nwaiting="+actual?.TaskWaiting+" fetchingGear="+actual?.FetchingGear+" gearRole="+actual?.GearRole+" hands="+Hand(PossessionPlace.RightHand)+" | "+Hand(PossessionPlace.LeftHand)+" ownedTools="+tools+" worldTools="+worldTools+
                        "\nforgeDistance="+(actual==null||forge==null?double.NaN:HumanDistance(actual.Planet,forge.Position))+" routineDistance="+(actual?.Routine==null?double.NaN:HumanDistance(actual.Planet,LivingPosition(group,actual.Routine.Position)))+" navigation="+actual?.Motor.X+","+actual?.Motor.Z+" -> "+actual?.NavigationX+","+actual?.NavigationZ+" speed="+actual?.TargetSpeed+
                        "\nmaterial="+actual?.MaterialTask?.Purpose+" materialWork="+actual?.MaterialTask?.Work+" threat="+actual?.Threat?.Response+" paused="+paused+" frozen="+livingBenchmarkFreeze+" campSeconds="+Camp.SimulatedSeconds+"\nobstruction="+obstruction;
                }
                while(!ShopReady()&&Time.unscaledTimeAsDouble<until)
                {if(Time.unscaledTimeAsDouble>=status){status=Time.unscaledTimeAsDouble+4;File.WriteAllText(Path.Combine(output,"smithy-readiness.txt"),SmithProof());}yield return null;}
                File.WriteAllText(Path.Combine(output,"smithy-readiness.txt"),SmithProof());
                if(!ShopReady())Capture(Path.Combine(output,"smithy-blocked-actual-view.png"));
                Check(ShopReady(),"A real scheduled adult reaches the owned forge and lights its actual finite charcoal charge with real held tools");
                CheckDrawnSurvey(cover,"Smithy canopy");
                var smithPlan=house.Blueprint;var smithCamera=HouseAt(house,new V(smithPlan.WidthM*.3625,2.1,smithPlan.DepthM*.5+1.6));var smithFocus=HouseAt(house,new V(smithPlan.WidthM*.3625,1.0,smithPlan.DepthM*.27));
                yield return Shot("01-working-household-smithy",smithCamera,smithFocus,40,simulatePeople:true);
                paused=false;livingBenchmarkFreeze=false;until=Time.unscaledTimeAsDouble+180;
                while(forge.Copper.Later.IronRecoveredKg<.149999&&Time.unscaledTimeAsDouble<until)
                {if(Time.unscaledTimeAsDouble>=status){status=Time.unscaledTimeAsDouble+4;File.WriteAllText(Path.Combine(output,"smithy-work.txt"),SmithProof());}yield return null;}
                forge.Copper.Validate();
                var nails=Inventory.Items.Where(p=>p.Kind==PossessionKind.IronNails&&p.OwnerHousehold==forge.NpcHousehold&&p.OwnerGroup==band).ToArray();
                Check(forge.Copper.Later.IronRecoveredKg>=.149999&&nails.Length>0&&Math.Abs(nails.Sum(p=>p.LaterMetal?.IronKg??0)-forge.Copper.Later.IronRecoveredKg)<1e-7,"The actual NPC produces owned physical nails, consuming the conserved iron charge rather than fabricating an output");
                Check(forge.Copper.CharcoalBurnedKg>0&&forge.Copper.CharcoalKg<2&&forge.Copper.Later.IronKg<.8,"Observed forging consumes actual fuel and iron stock");
                File.WriteAllText(Path.Combine(output,"smithy-work.txt"),SmithProof());File.WriteAllText(Path.Combine(output,"smithy-owned-hearth.json"),WorldJson.Write(forge));
                report.Add("SCOPE One ordinary generated household smithy, actual adult travel/gear/ignition/hot work/owned output and strict canopy terrain admission; no actor, building or stock injection and no FPS claim.");yield break;
            }
            if(Environment.GetCommandLineArgs().Contains("--worldgen-npc-ruler-check"))
            {yield return CheckNativeRulerDeath(group,output,report);yield break;}
            var home=homes.Where(h=>campVisuals.ContainsKey(h.Id)).OrderBy(h=>h.Blueprint.FloorHeights.Max()-h.Blueprint.FloorHeights.Min()).ThenBy(h=>HumanDistance(h.Position,group.Anchor)).First();
            var plan=home.Blueprint;var door=PermanentDwellings.Entrance(plan);var outward=PermanentDwellings.EntranceOutward(plan);var eyeDoor=door+new V(0,1.7,0);
            // Emit a representative ordinary street view before further checks
            // and exports, after the ordinary street-neighbourhood reveal.
            var streetAlong=new V(outward.Z,0,-outward.X);
            yield return Shot("01-real-town-street",HouseAt(home,eyeDoor+outward*1.6),HouseAt(home,eyeDoor+outward*1.6+streetAlong*12),Math.Min(180,group.Situation.Camp.SettlementRadiusM),true);
            Camp.Validate();Check(true,"The native town's owned camp validates with complete finite construction parts");
            Check(homes.All(h=>h.Blueprint.FloorHeights?.Length==9&&h.Blueprint.FloorHeights.All(double.IsFinite)&&h.Blueprint.Footprint!=null&&h.OwnedMaterials().Any()&&h.OwnedMaterials().All(p=>p.MassKg>0&&p.OwnerGroup==band&&p.OwnerHousehold==h.NpcHousehold)),"Actual homes retain finite surveyed footings, polygon plans and household-owned construction materials");
            Check(livingPeople.Count>0&&livingPeople.Count<=96&&livingPeople.Values.All(a=>a.ResidentId>0&&a.Resident!=null&&a.Resident.Id==a.ResidentId&&a.Routine!=null),"Physical town residents retain actual named identities and schedules within the 96-actor budget");
            CheckDrawnSurvey(home,"Representative household");
            // Household readiness is not civic visual readiness. Approach the
            // real public centre through the normal observer before requiring
            // its near object, which may still be awaiting ground or the bounded
            // NPC visual-creation budget while distant shells already render.
            var hallCentre=At(group.Anchor);var hallCamera=hallCentre+new Vector3(12,4.2f,12);
            paused=false;livingBenchmarkFreeze=false;motion.Place(hallCentre.x+originX+8,hallCentre.z+originZ,CampFloor(hallCentre.x+originX+8,hallCentre.z+originZ));motion.Flying=false;
            landscapeReviewCamera=hallCamera;landscapeReviewRotation=Quaternion.LookRotation(hallCentre+Vector3.up*3-hallCamera,Vector3.up);UpdateCamera();
            CampObject ActualHall()=>Camp.Objects.FirstOrDefault(c=>c.NpcGroup==band&&c.NpcSite==site&&c.Blueprint?.CivicHall==true);
            bool HallReady(CampObject c)=>c!=null&&CampBlueprints.Complete(c.Blueprint)&&campVisuals.TryGetValue(c.Id,out var visual)&&visual.Root!=null&&visual.Root.activeInHierarchy;
            string HallProof()
            {
                var source=group.UrbanProjection?.FirstOrDefault(c=>c.Blueprint?.CivicHall==true);var actual=ActualHall();bool suitable=true,groundReady=source!=null&&UrbanHouseGroundReady(source,out suitable);
                bool visual=actual!=null&&campVisuals.TryGetValue(actual.Id,out var v)&&v.Root!=null,active=actual!=null&&campVisuals.TryGetValue(actual.Id,out var a)&&a.Root!=null&&a.Root.activeInHierarchy;
                return "observerDistance="+HumanDistance(group.Anchor,Position)+" projected="+(source!=null)+" sourceComplete="+(source!=null&&CampBlueprints.Complete(source.Blueprint))+" actual="+(actual!=null)+" actualComplete="+(actual!=null&&CampBlueprints.Complete(actual.Blueprint))+" floorSamples="+(actual?.Blueprint.FloorHeights?.Length??0)+" visual="+visual+" active="+active+" groundReady="+groundReady+" suitable="+suitable+" pageDirty="+group.CampPageDirty+" objects="+Camp.Objects.Count+" visuals="+campVisuals.Count;
            }
            until=Time.unscaledTimeAsDouble+90;status=0;var hall=ActualHall();
            while(!HallReady(hall)&&Time.unscaledTimeAsDouble<until)
            {
                if(Time.unscaledTimeAsDouble>=status){status=Time.unscaledTimeAsDouble+4;File.WriteAllText(Path.Combine(output,"hall-readiness.txt"),HallProof());}
                yield return null;hall=ActualHall();
            }
            File.WriteAllText(Path.Combine(output,"hall-readiness.txt"),HallProof());
            Check(HallReady(hall),"After an ordinary approach, the actual communal civic hall has a complete material-backed blueprint and an active native visual");
            CheckDrawnSurvey(hall,"Public hall");
            yield return Shot("03-public-hall-court",HouseAt(hall,new V(12,4.2,12)),HouseAt(hall,new V(0,3,0)));
            if(Environment.GetCommandLineArgs().Contains("--worldgen-npc-audience-hall-check"))
            {
                var hallPlan=hall.Blueprint;var hallParts=CampBlueprints.Components(hallPlan);
                Check(HumanCampLayout.IsRulingHouseCapital(sourceWorld.Prehistory.Foragers,group.Situation.Band)&&group.Situation.Camp.BuildingEra>=3&&hallPlan.RulingHouseHall,"The actual capital's ruling house uses its practiced later audience-hall architecture");
                Check(hallPlan.Footprint.Vertices.Length==8&&hallPlan.WidthM==10&&hallPlan.DepthM==16&&!hallPlan.Footprint.Contains(4.5,4)&&hallPlan.Footprint.Contains(4.5,-6),"The physical audience hall has the real T-shaped chamber range within its supported envelope");
                Check(CampBlueprints.Complete(hallPlan)&&hallParts.Count(p=>p.Name=="Audience dais timber")==7&&hallParts.Count(p=>p.Name=="High-seat back post")==2&&hallParts.Any(p=>p.Name=="Private council chamber partition")&&hall.OwnedMaterials().All(p=>p.MassKg>0&&p.OwnerGroup==band),"The actual dais, high seat and private chambers retain supplied worked construction parts");
                var shellPlan=HumanCampLayout.CivicHallPlan(group.Situation.Camp,sourceWorld.Recipe.Seed,hallPlan);
                Check(SameTownJson(WorldJson.Write(hallPlan),WorldJson.Write(shellPlan)),"Distant projection prefers the exact physical hall rather than changing its form from current government");
                // Stand in a real side aisle, leaving the low dais and the
                // existing central screen doorway free in the actual geometry.
                var hallVisual=campVisuals[hall.Id].Root;var hallCollider=hallVisual.GetComponent<MeshCollider>();
                var aisleStart=HouseAt(hall,new V(2.55,PermanentDwellings.Floor(hallPlan)+1,5));var aisleEnd=HouseAt(hall,new V(2.55,PermanentDwellings.Floor(hallPlan)+1,-4.5));
                Check(hallCollider!=null&&!hallCollider.Raycast(new Ray(transform.TransformPoint(aisleStart),transform.TransformDirection((aisleEnd-aisleStart).normalized)),out _,Vector3.Distance(aisleStart,aisleEnd)),"The actual rendered hall collider leaves the side aisle usable beside its low dais");
                yield return Shot("04-capital-audience-interior",HouseAt(hall,new V(2.1,PermanentDwellings.Floor(hallPlan)+1.7,4.8)),HouseAt(hall,new V(0,PermanentDwellings.Floor(hallPlan)+1.15,-4.4)));
                File.WriteAllText(Path.Combine(output,"audience-hall.json"),WorldJson.Write(hall));
                report.Add("SCOPE One actual ruling-house capital audience hall, finite supplied geometry, clear side-aisle collision and exterior/interior photos; no palace complex, fortifications, actor injection or FPS claim.");
            }
            double radius=Math.Max(40,group.Situation.Camp.SettlementRadiusM);var focus=At(group.Anchor,3);float distance=(float)Math.Min(240,radius*.9+30),rise=(float)Math.Min(75,radius*.3+15);
            yield return Shot("02-real-town-skyline",focus+new Vector3(distance,rise,distance*.8f),focus,radius,true);
            if(Environment.GetCommandLineArgs().Contains("--worldgen-npc-village-visual-only"))
            {File.WriteAllText(Path.Combine(output,"review-scope.txt"),"Ordinary city visit, actual supported household homes, finite owned construction, native street/skyline/public hall and nine-point drawn/canonical-ground agreement only. Existing door, movement and full-session save checks are intentionally not repeated in this visual review.");yield break;}
            TerrainHandoff.Coordinates(frame,home.Position,out double homeX,out double homeZ);motion.Place(homeX,homeZ,VisibleGround(homeX,homeZ,0));
            paused=false;livingBenchmarkFreeze=false;until=Time.unscaledTimeAsDouble+120;
            while((!Camp.Objects.Any(o=>o.Id==home.Id)||!campVisuals.TryGetValue(home.Id,out var returned)||returned.Root==null||!returned.Root.activeInHierarchy)&&Time.unscaledTimeAsDouble<until)yield return null;
            Check(Camp.Objects.Any(o=>o.Id==home.Id)&&campVisuals.TryGetValue(home.Id,out var returnedHome)&&returnedHome.Root!=null&&returnedHome.Root.activeInHierarchy,"Returning from the skyline camera restores the same normal nearby house page");
            home=Camp.Objects.First(o=>o.Id==home.Id);plan=home.Blueprint;door=PermanentDwellings.Entrance(plan);outward=PermanentDwellings.EntranceOutward(plan);eyeDoor=door+new V(0,1.7,0);
            // Exercise the normal interaction method against the actual owned
            // door/collider; pause only the unrelated schedules for this probe.
            paused=true;livingBenchmarkFreeze=true;plan.GateOpen=false;plan.Revision++;InvalidateCampVisual(home);campUpdateAt=0;UpdateCamp();Physics.SyncTransforms();
            var doorCenter=LaterDwellings.DoorHinge(plan)+LaterDwellings.DoorSpan(plan)*.5+new V(0,.95,0);var doorFocus=HouseAt(home,doorCenter);
            landscapeReviewCamera=HouseAt(home,door+outward*1.7+new V(0,1.6,0));landscapeReviewRotation=Quaternion.LookRotation(doorFocus-landscapeReviewCamera.Value,Vector3.up);
            // A detached photo camera does not extend the player's reach.
            // Exercise E with the actual observer standing at this doorway.
            double doorX=landscapeReviewCamera.Value.x+originX,doorZ=landscapeReviewCamera.Value.z+originZ;
            motion.Place(doorX,doorZ,CampFloor(doorX,doorZ));UpdateCamera();
            var doorRay=new Ray(view.transform.localPosition,view.transform.forward);bool doorHit=BlueprintRay(home,doorRay,out float hitDistance);
            File.WriteAllText(Path.Combine(output,"door-contact.txt"),"installed="+LaterDoorInstalled(plan)+" observerDistance="+HumanDistance(home.Position,Position)+" camera="+view.transform.localPosition+" focus="+doorFocus+" colliderHit="+doorHit+" distance="+hitDistance+" reach="+InventoryReach(doorFocus));
            Check(LaterDoorTarget(float.MaxValue,out var aimedDoor)&&aimedDoor.Id==home.Id,"Player aim identifies the actual fitted plank door and its collider");
            Check(TryLaterDoorInteract(float.MaxValue)&&plan.GateOpen,"The normal player interaction opens the same finite supplied door");
            campUpdateAt=0;UpdateCamp();Physics.SyncTransforms();var toward=HouseAt(home,door-outward*1.5+new V(0,1,0));var from=HouseAt(home,door+outward*1.5+new V(0,1,0));
            var doorCollider=campVisuals[home.Id].Root.GetComponent<MeshCollider>();
            Check(!doorCollider.Raycast(new Ray(transform.TransformPoint(from),transform.TransformDirection((toward-from).normalized)),out _,Vector3.Distance(from,toward)),"Opening removes collision from the real doorway passage instead of only changing appearance");
            // Frame the real open entrance, room partition and wall joinery.
            Check(CampBlueprints.Components(plan).Any(c=>c.Name=="Door lintel")&&CampBlueprints.Components(plan).Any(c=>c.Name=="Window lintel")&&CampBlueprints.Components(plan).Any(c=>c.Name=="Room partition"),"The actual house has fitted doorway/window frames and a separated inner room");
            yield return Shot("03-house-interior-doorway",HouseAt(home,eyeDoor-outward*1.1),HouseAt(home,door-outward*5+new V(0,1.5,0)));
            var outline=plan.Footprint.Vertices;int window=Enumerable.Range(0,outline.Length).First(i=>i!=PermanentDwellings.EntranceEdge(plan)&&(outline[(i+1)%outline.Length]-outline[i]).Length>=3.3);var midpoint=(outline[window]+outline[(window+1)%outline.Length])*.5;var along=(outline[(window+1)%outline.Length]-outline[window]).Unit;var normal=new V(along.Z,0,-along.X);if(plan.Footprint.Contains(midpoint.X+normal.X*.05,midpoint.Z+normal.Z*.05))normal=normal*-1;
            var windowEye=midpoint+new V(0,PermanentDwellings.Floor(plan)+1.65,0);yield return Shot("04-house-window-frame",HouseAt(home,windowEye+normal*2.2+along*.5),HouseAt(home,windowEye));
            // Let an existing named person's schedule produce the walking pose;
            // no resident, clothing or task is manufactured for the receipt.
            livingBenchmarkFreeze=false;landscapeReviewCamera=null;until=Time.unscaledTimeAsDouble+45;HumanActor walker=null;
            while(walker==null&&Time.unscaledTimeAsDouble<until)
            {walker=livingPeople.Values.Where(a=>a.GroupId==band&&a.Resident.AgeYears>=16&&a.Speed>.3f&&a.Belongings?.Items.Any(p=>PaleolithicClothing.Garment(p)&&PortableTechnology.Worn(p.Place))==true).OrderBy(a=>HumanDistance(a.Planet,Position)).FirstOrDefault();yield return null;}
            Check(walker!=null,"A real scheduled named resident is walking in their actual owned clothing");
            V before=walker.Planet;until=Time.unscaledTimeAsDouble+1.2;while(Time.unscaledTimeAsDouble<until)yield return null;
            double travel=HumanDistance(before,walker.Planet);Check(travel>.1,"The photographed resident actually travels through the town rather than receiving a fabricated walking pose");
            var clothes=walker.Belongings.Items.Where(p=>PaleolithicClothing.Garment(p)&&PortableTechnology.Worn(p.Place)).ToArray();Check(clothes.All(p=>p.OwnerPerson==walker.ResidentId&&p.OwnerGroup==band&&p.OwnerHousehold==walker.Resident.Household),"The walking resident's drawn garments retain their actual person and household ownership");
            var personFocus=walker.Root.transform.localPosition+Vector3.up*.9f;var personAngle=Quaternion.Euler(0,walker.Yaw,0);yield return Shot("05-owned-npc-clothing-walk",personFocus+personAngle*new Vector3(2.5f,.45f,3.5f),personFocus);
            paused=true;livingBenchmarkFreeze=true;while(livingWork!=null)yield return null;
            CaptureLivingHumans();StoreLivingCamp(group);var packet=PlayerRules.Copy();StorePlayer(packet);packet.Validate();var copy=packet.Copy();var json=WorldJson.Read<PlaySession>(WorldJson.Write(packet));
            string expectedCamp=WorldJson.Write(packet.Camp),expectedHumans=WorldJson.Write(packet.Humans),expectedItems=WorldJson.Write(packet.Inventory);copy.Validate();json.Validate();
            string expectedSession=WorldJson.Write(packet),copiedSession=WorldJson.Write(copy),decodedSession=WorldJson.Write(json);
            File.WriteAllText(Path.Combine(output,"town-session-before.json"),expectedSession);
            File.WriteAllText(Path.Combine(output,"town-session-copy.json"),copiedSession);
            File.WriteAllText(Path.Combine(output,"town-session-decoded.json"),decodedSession);
            File.WriteAllText(Path.Combine(output,"town-save-comparison.txt"),"copyCamp="+(WorldJson.Write(copy.Camp)==expectedCamp)+" decodedCamp="+(WorldJson.Write(json.Camp)==expectedCamp)+" decodedHumans="+(WorldJson.Write(json.Humans)==expectedHumans)+" decodedInventory="+(WorldJson.Write(json.Inventory)==expectedItems));
            Check(copiedSession==expectedSession&&SameTownJson(expectedSession,decodedSession),"Current full-session Copy/Store/JSON retains every field, exact IDs, objects, finite materials, local people and possession ownership");
            var save=Task.Run(()=>new WorldLibrary(Path.GetFullPath(Path.Combine(output,"save-library"))).SaveNew("Natural later town",sourceWorld,play:packet));while(!save.IsCompleted)yield return null;var entry=save.GetAwaiter().GetResult();
            var read=Task.Run(()=>WorldLibrary.ReadPlaySession(entry.SnapshotPath));while(!read.IsCompleted)yield return null;var cold=read.GetAwaiter().GetResult();cold.Validate();
            Check(SameTownJson(expectedSession,WorldJson.Write(cold)),"Normal world-library save cold-read preserves the full current session, town, visited-page provenance, owned people and material ledgers");
            Check(sourceWorld.Prehistory.Hash==historyHash,"The town review leaves its supplied regional history unchanged");
            File.WriteAllText(Path.Combine(output,"town-session.json"),WorldJson.Write(packet));File.WriteAllText(Path.Combine(output,"town-community.json"),WorldJson.Write(group.Residents));
            File.WriteAllText(Path.Combine(output,"town-summary.txt"),"band="+band+" site="+site+" population="+group.Situation.Band.People+" buildingEra="+group.Situation.Camp.BuildingEra+" radius="+radius+" detailedHomes="+homes.Length+" physicalPeople="+livingPeople.Count+" photographedPerson="+walker.ResidentId+" walkedMetres="+travel+" history="+historyHash+"; "+UrbanProof());
        }
        finally
        {
            for(int i=0;i<hiddenViewer.Length;i++)if(hiddenViewer[i]!=null)hiddenViewer[i].enabled=viewerEnabled[i];
            paused=priorPaused;livingBenchmarkFreeze=priorFreeze;TestWeatherOverride=priorWeather;landscapeReviewCamera=priorCamera;landscapeReviewRotation=priorRotation;UpdateCamera();
        }
    }

    [Serializable] public sealed class NativeRulerReceipt
    {
        public long Band,Serial,Person,DeathSeconds,Successor;public int Polity,PhysicalCount;
        public string Name,SuccessorName,BeforeHash,AfterHash;public double NaturalDeathYear;
    }
    IEnumerator CheckNativeRulerDeath(LivingGroup group,string output,List<string> report)
    {
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException("NATIVE RULER "+why);report.Add("PASS "+why);Debug.Log("NATIVE RULER PASS "+why);}
        long band=group.Situation.Band.Id;var before=sourceWorld.Prehistory;
        StoreLivingCamp(group);
        var liveObjects=Camp.Objects.Where(o=>o.NpcGroup==band&&o.NpcSite==group.Situation.Camp.Id).ToArray();
        var liveMemory=LivingState.Camps.Single(c=>c.Site==group.Situation.Camp.Id);
        Check(liveObjects.Length>0&&liveObjects.All(o=>ReferenceEquals(liveMemory.Objects.Single(m=>m.Id==o.Id),o)),"Active camp memory retains the same actual local objects rather than cloning every house after an NPC action");
        long controlAllocation=GC.GetAllocatedBytesForCurrentThread();var allocationProbe=new byte[1024];bool allocationSupported=GC.GetAllocatedBytesForCurrentThread()>controlAllocation;GC.KeepAlive(allocationProbe);
        long allocationBefore=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<5;i++)StoreLivingCamp(group);long liveAllocation=GC.GetAllocatedBytesForCurrentThread()-allocationBefore;
        allocationBefore=GC.GetAllocatedBytesForCurrentThread();for(int i=0;i<5;i++)foreach(var obj in liveObjects)GC.KeepAlive(obj.Copy());long formerAllocation=GC.GetAllocatedBytesForCurrentThread()-allocationBefore;
        File.WriteAllText(Path.Combine(output,"camp-memory-allocation.txt"),"objects="+liveObjects.Length+"; allocation counter supported="+allocationSupported+"; five current captures="+liveAllocation+" bytes; five former deep-object copies="+formerAllocation+" bytes; allocation comparison only, not FPS");
        if(allocationSupported)Check(liveAllocation<formerAllocation/4,"Routine camp capture allocates less than a quarter of the former whole-house/material cloning path");
        else report.Add("NOT MEASURED Per-thread allocation counter unavailable; no byte or FPS claim");
        var office=ForagerNotablePeople.AtBand(before.Foragers,band,LivingClock.Years);
        Check(office!=null,"The visited natural town is the capital of a living, actually bound current officeholder");
        int polityId=office.State;long serial=before.Foragers.Polities[polityId].Serial,id=office.LocalPersonId;
        HumanActor actor=null;double until=Time.unscaledTimeAsDouble+90,admissionAt=0;
        void AdmissionReceipt()
        {
            var planned=group.Activities.FirstOrDefault(a=>a.Person==id);var text=new StringBuilder();
            text.AppendLine("person="+id+" name="+office.Name+" actual="+(actor!=null)+" physicalCount="+livingPeople.Count+" sourceResident="+group.Residents.Members.Any(p=>p.Id==id)+" plannedRole="+planned?.Role+" actualRole="+actor?.Routine?.Role+" civicDistance="+(actor==null?double.NaN:HumanDistance(actor.Planet,group.Anchor)));
            TerrainHandoff.Coordinates(frame,group.Anchor,out double anchorX,out double anchorZ);
            string Point(V p){TerrainHandoff.Coordinates(frame,p,out double x,out double z);return (x-anchorX)+","+(z-anchorZ)+"m from civic anchor";}
            if(planned!=null)text.AppendLine("planned="+Point(LivingPosition(group,planned.Position))+" destination="+Point(LivingPosition(group,planned.Destination))+" activity="+planned.Activity);
            if(actor!=null)
            {
                var house=LivingHouse(actor);
                text.AppendLine("actualActivity="+actor.CurrentActivity+" task="+actor.TaskDetail+" waiting="+actor.TaskWaiting+" position="+Point(actor.Planet));
                text.AppendLine("navigation="+(actor.NavigationX-anchorX)+","+(actor.NavigationZ-anchorZ)+" speed="+actor.Speed+" targetSpeed="+actor.TargetSpeed+" heading="+actor.Yaw+" targetHeading="+actor.TargetYaw+" age="+actor.SimulationAge);
                text.AppendLine("tender="+(group.TenderDuty?.Person==id)+" tenderRemaining="+(group.TendUntil-Time.unscaledTimeAsDouble)+" campWorker="+group.CampWorkers.Contains(id)+" needsCampWork="+group.NeedsCampWork+" campTask="+actor.CampTask?.Object+" part="+actor.CampTask?.Part+" materialPurpose="+actor.MaterialTask?.Purpose+" delivering="+actor.MaterialTask?.Delivering);
                text.AppendLine("danger="+actor.Threat?.Response+" gear="+actor.GearRole+" fetchingGear="+actor.FetchingGear+" dailyMissing="+actor.Daily?.Missing+" avoidRemaining="+(actor.AvoidUntil-actor.SimulationAge)+" wall="+actor.NpcWallCollider?.name);
                text.AppendLine("house="+house?.Id+" housePosition="+(house==null?"none":Point(house.Position))+" doorOpen="+house?.Blueprint?.GateOpen+" dryGoalCached="+actor.HasSafeGoal+" safeGoal="+(actor.HasSafeGoal?Point(actor.GoalSafe):"none"));
            }
            File.WriteAllText(Path.Combine(output,"ruler-admission.txt"),text.ToString());
        }
        while(Time.unscaledTimeAsDouble<until)
        {
            livingPeople.TryGetValue(id,out actor);
            if(Time.unscaledTimeAsDouble>=admissionAt){admissionAt=Time.unscaledTimeAsDouble+5;AdmissionReceipt();}
            if(actor?.Health>0&&actor.Routine?.Role=="CouncilBusiness"&&actor.CurrentActivity==HumanActivity.Socialise&&HumanDistance(actor.Planet,group.Anchor)<30)break;
            yield return null;
        }
        AdmissionReceipt();
        Check(actor?.Health>0&&actor.Root.activeInHierarchy&&actor.ResidentId==id&&actor.Resident.Id==id&&actor.Resident.Name==office.Name&&actor.Resident.Female==office.LocalPerson.Female&&actor.Resident.BirthYear==office.LocalPerson.BirthYear&&actor.Resident.DeathYear==office.LocalPerson.DeathYear,"The ordinary physical actor has the government's exact immutable person ID, name, sex and lifespan");
        Check(livingPeople.Count<=96&&actor.Routine.Role=="CouncilBusiness"&&actor.CurrentActivity==HumanActivity.Socialise&&HumanDistance(actor.Planet,group.Anchor)<30&&HumanDistance(actor.Planet,Position)<240,"The actual ruler reaches daytime public business near the real civic centre within the ordinary 96-actor budget");
        livingBenchmarkFreeze=true;paused=false;
        var focus=actor.Root.transform.localPosition+Vector3.up;
        var camera=focus+new Vector3(4,1.5f,6);
        landscapeReviewCamera=camera;landscapeReviewRotation=Quaternion.LookRotation(focus-camera,Vector3.up);
        // The ruler is already naturally admitted at public business. Move only
        // the observer to this nearby photo position, as in the town Shot path,
        // and let ordinary coverage/fog reveal catch up before the actual draw.
        motion.Place(camera.x+originX,camera.z+originZ,CampFloor(camera.x+originX,camera.z+originZ));motion.Flying=false;UpdateCamera();
        double needed=Vector3.Distance(camera,focus)+64,statusAt=0;until=Time.unscaledTimeAsDouble+180;
        bool ReadyForPhoto()=>InitialViewReady&&CenterReady&&(view.cullingMask&(1<<30))!=0&&(AllReady||terrainRevealRadius>=needed)&&StreamingFogDistance>=needed&&renderedStreamingFog>=needed&&landMaterial.GetFloat("_FogDistance")>=needed;
        while(!ReadyForPhoto()&&Time.unscaledTimeAsDouble<until)
        {
            if(Time.unscaledTimeAsDouble>=statusAt){statusAt=Time.unscaledTimeAsDouble+4;File.WriteAllText(Path.Combine(output,"ruler-photo-readiness.txt"),"needed="+needed+" centre="+CenterReady+" initial="+InitialViewReady+" terrain="+terrainRevealRadius+" streamingFog="+StreamingFogDistance+" renderedFog="+renderedStreamingFog+" materialFog="+landMaterial.GetFloat("_FogDistance"));}
            yield return null;
        }
        Check(ReadyForPhoto(),"Ordinary visible terrain and rendered/material fog extend beyond the actual camera-to-ruler distance and photo margin");
        paused=true;UpdateCamera();
        Capture(Path.Combine(output,"ruler-before-death.png"));
        double naturalDeath=office.LocalPerson.DeathYear;
        DamageHuman(actor,10000,null,Vector3.forward,0,PlayerPropertyKey);
        var memory=LivingState.People.FirstOrDefault(p=>p.Person==id);
        Check(actor.Health==0&&memory?.Dead==true&&memory.OfficeholderDeath?.Id==id&&!memory.OfficeholderDeathApplied&&memory.OfficeholderPolitySerial==serial,"Ordinary physical damage creates one saved, unacknowledged exact ruler death through the production callback");
        long died=memory.OfficeholderDeathSeconds;double diedYear=died/(double)SimulationTime.Year;
        Check(diedYear<naturalDeath,"The witnessed physical death precedes the ruler's analytical natural death");
        var runtime=FindAnyObjectByType<WorldGenRuntime>();until=Time.unscaledTimeAsDouble+90;
        while(!memory.OfficeholderDeathApplied&&Time.unscaledTimeAsDouble<until){runtime.PollNotablePublicationReview();yield return null;}
        var after=sourceWorld.Prehistory;var successor=after.Foragers.Polities[polityId];
        Check(memory.OfficeholderDeathApplied&&successor.Serial==serial&&successor.Officeholder!=null&&successor.Officeholder.LocalPersonId!=id&&successor.Officeholder.LocalPerson.DeathYear>diedYear&&successor.Officeholder.LocalPerson.BirthYear+18<=diedYear,"The existing owned-session publication acknowledges the actual death and installs a different real living adult successor");
        Check(after.Foragers.NotableDeaths.Count(p=>p.Id==id)==1&&after.Foragers.NotableDeaths.Single(p=>p.Id==id).DeathYear==diedYear,"The published history contains exactly one sparse early-death exception at the saved timestamp");
        var engine=new Prehistory(sourceWorld);var residents=engine.ForagerBand(after,group.Situation.Band.Cohort,engine.ForagerBandOrdinal(after,band),new[]{0},diedYear);
        Check(residents.Members.All(p=>p.Id!=id)&&residents.Members.Any(p=>p.Id==successor.Officeholder.LocalPersonId),"Ordinary deterministic household reconstruction excludes the dead ruler and includes the exact successor");
        CaptureLivingHumans();StoreLivingCamp(group);var packet=PlayerRules.Copy();StorePlayer(packet);packet.Validate();
        Check(liveObjects.All(o=>!ReferenceEquals(packet.Humans.Camps.Single(c=>c.Site==group.Situation.Camp.Id).Objects.Single(m=>m.Id==o.Id),o)&&!ReferenceEquals(packet.Camp.Objects.Single(m=>m.Id==o.Id),o)),"The actual save capture still detaches local objects from the running camp");
        long successorId=successor.Officeholder.LocalPersonId;
        var saved=Task.Run(()=>
        {
            var entry=new WorldLibrary(Path.GetFullPath(Path.Combine(output,"ruler-save-library"))).SaveNew("Witnessed ruler succession",sourceWorld,play:packet);
            return (World:WorldFile.ReadFile(entry.SnapshotPath),Play:WorldLibrary.ReadPlaySession(entry.SnapshotPath));
        });
        while(!saved.IsCompleted)yield return null;var cold=saved.GetAwaiter().GetResult();
        var coldMemory=cold.Play.Humans.People.Single(p=>p.Person==id);var coldPolity=cold.World.Prehistory.Foragers.Polities[polityId];
        Check(coldMemory.Dead&&coldMemory.OfficeholderDeathApplied&&coldMemory.OfficeholderDeathSeconds==died&&coldPolity.Officeholder.LocalPersonId==successorId&&cold.World.Prehistory.Foragers.NotableDeaths.Single(p=>p.Id==id).DeathYear==diedYear,"Normal current world/session cold save retains the acknowledged exact death and the same living successor without resurrection");
        File.WriteAllText(Path.Combine(output,"ruler-succession.json"),WorldJson.Write(new NativeRulerReceipt{Band=band,Polity=polityId,Serial=serial,Person=id,Name=office.Name,DeathSeconds=died,NaturalDeathYear=naturalDeath,Successor=successorId,SuccessorName=successor.Officeholder.Name,PhysicalCount=livingPeople.Count,BeforeHash=before.Hash,AfterHash=after.Hash}));
    }
}

public sealed partial class WorldGenRuntime
{
    // The existing town harness owns a standalone explorer. Bind that exact
    // fixture to the disabled bootstrap runtime so this optional check exercises
    // the production death queue, task ownership and publication acknowledgement.
    public void BeginNotablePublicationReview(World reviewWorld,PlaySession reviewPlay,LocalTerrainExplorer explorer,Prehistory engine)
    {
        if(enabled||!Environment.GetCommandLineArgs().Contains("--worldgen-npc-ruler-check"))throw new InvalidOperationException("Notable publication review requires the disabled native town harness.");
        world=humanWorld=reviewWorld;play=reviewPlay;terrainExplorer=explorer;humans=engine;worldReady=true;screen="Simulation";
        humanCancellation=new System.Threading.CancellationTokenSource();
        explorer.OfficeholderDeathReported+=memory=>QueueOfficeholderDeath(reviewWorld,memory);
    }
    public void PollNotablePublicationReview()
    {
        PollHumans();if(!string.IsNullOrEmpty(error))throw new InvalidOperationException(error);
    }
}
