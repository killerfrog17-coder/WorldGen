using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Serialization;

public sealed partial class LocalTerrainExplorer
{
    IEnumerator CheckMesolithicFlow(string output,List<string> report)
    {
        Application.targetFrameRate=60; // Visual/gameplay check, not an FPS measurement.
        double loadedBy=Time.unscaledTimeAsDouble+120;while(!InitialViewReady&&Time.unscaledTimeAsDouble<loadedBy)yield return null;
        if(!InitialViewReady)throw new InvalidOperationException("Mesolithic visual check never cleared the actual initial loading gate.");
        void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);report.Add("PASS "+message);Debug.Log("MESOLITHIC CHECK PASS "+message);}
        IEnumerator Shot(string name,Vector3 camera,Vector3 target)
        {
            landscapeReviewCamera=camera;landscapeReviewRotation=Quaternion.LookRotation(target-camera,Vector3.up);UpdateCamera();
            for(int i=0;i<30;i++)yield return null;yield return new WaitForEndOfFrame();
            var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(output,name+".png"),image.EncodeToPNG());Destroy(image);
        }
        InitializeInventory();PlayerRules.Mode=GameMode.Creative;ApplyPlayerMode();SetInventoryOpen(false);
        npcModel??=new NpcModelClient();npcModel.Config.Enabled=false; // This fixture only; never save model preferences.
        WeatherControl.Set("clear");PlayerRules.SetLocalSolarHour(11,Math.Atan2(Position.Y,Position.X)*180/Math.PI);SetDaylight(LocalSolarHour,skyYear);humanReviewBodyMask=0;
        var args=Environment.GetCommandLineArgs();
        if(args.Contains("--worldgen-mesolithic-dogs-review")){humanReviewBodyMask=-1;yield return CheckMesolithicDogsFlow(output,report);yield break;}
        if(args.Contains("--worldgen-mesolithic-plants-review")){humanReviewBodyMask=-1;yield return CheckMesolithicPlantsFlow(output,report);yield break;}
        if(args.Contains("--worldgen-mesolithic-water-review")&&!args.Contains("--worldgen-mesolithic-review")){humanReviewBodyMask=-1;yield return CheckMesolithicWaterFlow(output,report);yield break;}
        var created=new List<CampObject>();
        try
        {
            foreach(var design in new[]{CampDesign.TimberRoundhouse,CampDesign.TimberOvalHouse,CampDesign.SunkenHouse,CampDesign.FreeformHouse})
            {
                CampBlueprint plan=CampBlueprints.Create(design,design==CampDesign.FreeformHouse?6:4.5,design==CampDesign.FreeformHouse?6:design==CampDesign.TimberOvalHouse?6:4.5,CampCover.Reed,layoutSeed:903+(int)design);
                if(design==CampDesign.FreeformHouse){plan.Footprint=BuildingFootprint.Polygon(new V(-3,0,-3),new V(3,0,-3),new V(3,0,-.6),new V(.2,0,-.6),new V(.2,0,3),new V(-3,0,3));plan.DoorEdge=0;}
                bool found=false;Vector3 point=default;
                for(int ring=0;ring<28&&!found;ring++)for(int i=0;i<16&&!found;i++)
                {
                    double angle=i*Math.PI/8,x=motion.X+Math.Sin(angle)*(8+ring*3),z=motion.Z+Math.Cos(angle)*(8+ring*3);
                    if(created.Any(c=>HumanDistance(c.Position,frame.Position(x,z))<13))continue;
                    point=new Vector3((float)(x-originX),(float)CampFloor(x,z),(float)(z-originZ));found=BlueprintSite(plan,point,0,out _);
                }
                Check(found,"Dry, unobstructed surveyed site for "+design);
                CampObject house;
                if(design==CampDesign.FreeformHouse)
                {
                    var prior=new HashSet<string>(Camp.Objects.Select(c=>c.Id));blueprintPlacement=plan;drawnHousePoints.Clear();drawnHousePoints.AddRange(plan.Footprint.Vertices.Select(v=>point+new Vector3((float)v.X,0,(float)v.Z)));FinishDrawnHouse();
                    house=Camp.Objects.SingleOrDefault(c=>!prior.Contains(c.Id));Check(house?.Blueprint?.Footprint?.Vertices.Length==6,"The ordinary drawn-house finishing action places the concave player outline");plan=house.Blueprint;
                }
                else{house=new CampObject{Kind=CampKind.Blueprint,Position=frame.Position(point.x+originX,point.z+originZ),Blueprint=plan,LastSimulatedSeconds=Camp.SimulatedSeconds};Camp.Objects.Add(house);}
                created.Add(house);
                int budget=CampBlueprints.Components(plan).Count*3;while(!CampBlueprints.Complete(plan)&&budget-->0)BuildBlueprintPart(house);
                Check(CampBlueprints.Complete(plan),"Ordinary creative construction completes "+design);campUpdateAt=0;UpdateCamp();
                Check(campVisuals.ContainsKey(house.Id),"Actual fitted geometry resident for "+design);
                campMaskCheckAt=0;UpdateCampClearing();
                yield return Shot(design+"-outside",point+new Vector3(8,3.2f,9),point+Vector3.up*1.1f);
                double floor=PermanentDwellings.Floor(plan);
                yield return Shot(design+"-inside",point+new Vector3(0,(float)floor+1.4f,.1f),point+new Vector3(.3f,(float)floor+.9f,-2));
                if(design==CampDesign.SunkenHouse)
                {double x=point.x+originX,z=point.z+originZ;Check(Math.Abs(SurfaceGround(x,z)-(CampFloor(x,z)+PermanentDwellings.Floor(plan)))<.04,"The actual walking surface matches the prepared sunken floor");}
            }
            var free=created.Last();var origin=BlueprintOrigin(free);var small=CampBlueprints.Create(CampDesign.Windbreak,1,.25);
            Check(!BlueprintPlanOverlap(small,origin+new Vector3(1.6f,0,1.5f),0,free),"An L-shaped house leaves its notch available for another structure");
            var hideHouse=created[0];hideHouse.Blueprint.Cover=CampCover.Hide;HumanCampLayout.FitShelter(hideHouse,hideHouse.Blueprint.FloorHeights);
            foreach(var hide in hideHouse.OwnedMaterials().Where(CampRules.Hide)){hide.AppearanceSpecies="deer";hide.AppearanceCoat=1;hide.AppearanceSeed=731;}
            hideHouse.Blueprint.Revision++;InvalidateCampVisual(hideHouse);campUpdateAt=0;UpdateCamp();portableCoatWanted.Add("deer");
            double coatBy=Time.unscaledTimeAsDouble+40;while(!animalModels.ContainsKey("deer")&&Time.unscaledTimeAsDouble<coatBy)yield return null;portableAppearanceAt=0;UpdatePortableAppearances();
            Check(animalModels.ContainsKey("deer"),"Controlled donor-hide material fixture loads the original approved deer coat");
            var donors=portableRoots.Where(p=>p.Key!=null&&p.Key.transform.IsChildOf(campVisuals[hideHouse.Id].Root.transform)&&p.Value.AppearanceSpecies=="deer").ToArray();
            var coat=new MaterialPropertyBlock();if(donors.Length>0)donors[0].Key.GetComponent<Renderer>().GetPropertyBlock(coat);
            Check(donors.Length==1&&coat.GetTexture("_SourceCoats")==animalModels["deer"].Asset.Coats&&coat.GetFloat("_Coat")==1,"Walls and roof preserve the supplied hide coat in one batched donor draw");
            var hideOrigin=BlueprintOrigin(hideHouse);yield return Shot("donor-hide-house",hideOrigin+new Vector3(7,3,8),hideOrigin+Vector3.up*1.1f);
            var oldMaterials=new HashSet<string>(hideHouse.OwnedMaterials().Select(p=>p.Id));hideHouse.Blueprint.StoneFootings=true;hideHouse.Blueprint.Revision++;
            Check(!CampBlueprints.Complete(hideHouse.Blueprint),"Adding stone footings exposes real unfinished work without discarding the existing house");
            int footingBudget=CampBlueprints.Components(hideHouse.Blueprint).Count*3;while(!CampBlueprints.Complete(hideHouse.Blueprint)&&footingBudget-->0)BuildBlueprintPart(hideHouse);
            Check(CampBlueprints.Complete(hideHouse.Blueprint)&&oldMaterials.IsSubsetOf(hideHouse.OwnedMaterials().Select(p=>p.Id)),"Low stone footings complete with all original supplied wall and roof materials intact");
            campUpdateAt=0;UpdateCamp();yield return Shot("stone-footing-house",hideOrigin+new Vector3(6,2.3f,6),hideOrigin+Vector3.up*.8f);
            var session=new PlaySession();StorePlayer(session);WorldJson.Read<PlaySession>(WorldJson.Write(session)).Validate();Check(true,"Full current-version session capture/load accepts fitted polygon houses");
            var centres=created.Select(BlueprintOrigin).ToArray();Vector3 middle=centres.Aggregate(Vector3.zero,(a,b)=>a+b)/centres.Length;
            yield return Shot("houses-overview",middle+new Vector3(20,24,25),middle);
            File.WriteAllLines(Path.Combine(output,"house-sites.txt"),created.Select(c=>c.Blueprint.Design+" "+c.Position+" "+c.Blueprint.WidthM+" x "+c.Blueprint.DepthM));
        }
        finally{humanReviewBodyMask=-1;landscapeReviewCamera=null;CancelBlueprintWork();UpdateCamera();}
        File.WriteAllLines(Path.Combine(output,"house-checks.txt"),report);
        if(args.Contains("--worldgen-mesolithic-houses-review"))yield break;
        yield return CheckMesolithicPlantsFlow(output,report);
        yield return CheckMesolithicDogsFlow(output,report);
        if(args.Contains("--worldgen-mesolithic-water-review"))yield return CheckMesolithicWaterFlow(output,report);
    }
}
