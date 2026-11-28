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
    public IEnumerator CheckMesolithicPlantsFlow(string output,List<string> report)
    {
        void Check(bool ok,string text){if(!ok)throw new InvalidOperationException("MESOLITHIC PLANTS "+text);report.Add("PASS "+text);Debug.Log("MESOLITHIC PLANTS PASS "+text);}
        void Note(string text){report.Add("FIXTURE "+text);Debug.Log("MESOLITHIC PLANTS FIXTURE "+text);}
        IEnumerator Shot(string name)
        {for(int i=0;i<16;i++)yield return null;yield return new WaitForEndOfFrame();var shot=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(output,name+".png"),shot.EncodeToPNG());Destroy(shot);}
        void Aim(Vector3 target)
        {
            for(int i=0;i<4;i++){UpdateHumans();UpdateCamera();var direction=(target-view.transform.localPosition).normalized;heading=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;pitch=-Mathf.Asin(direction.y)*Mathf.Rad2Deg;UpdateCamera();}
            campGroundAt=0;Physics.SyncTransforms();
        }
        IEnumerator WorkDone(string action)
        {double limit=Time.unscaledTimeAsDouble+20;paused=false;while(worldToolWork!=null&&Time.unscaledTimeAsDouble<limit)yield return null;paused=true;Check(worldToolWork==null,"Ordinary timed player work finishes: "+action);}
        bool wasPaused=paused;var previousMode=PlayerRules.Mode;double previousMultiplier=PlayerRules.Settings.ItemCraftingTimeMultiplier;
        InitializeInventory();Directory.CreateDirectory(output);SetInventoryOpen(false);humanCamera.Restore(0,false);landscapeReviewCamera=null;paused=false;
        double until=Time.unscaledTimeAsDouble+35;
        while((!CenterReady||!scatterChunks.Values.Any(c=>c.Roots!=null&&c.Source.Instances.Any(p=>p.Kind==ScatterKind.Herb||p.Kind==ScatterKind.MidPlant)))&&Time.unscaledTimeAsDouble<until)yield return null;
        Check(CenterReady,"The current native terrain and interactive vegetation are loaded");paused=true;
        PlayerRules.Mode=GameMode.Survival;ApplyPlayerMode();Vitals.Restore();PlayerRules.Settings.ItemCraftingTimeMultiplier=.1;motion.Flying=false;
        WeatherControl.Set("clear");PlayerRules.SetLocalSolarHour(11,Math.Atan2(Position.Y,Position.X)*180/Math.PI);SetDaylight(LocalSolarHour,skyYear);
        foreach(var held in Inventory.Items.Where(p=>p.Place==PossessionPlace.LeftHand||p.Place==PossessionPlace.RightHand).ToArray())MovePossession(held.Id,PossessionPlace.Ground);
        var digger=HumanEquipment.Item(PossessionKind.DiggingStick,7193,"native-wild-plants",Position);Inventory.Items.Add(digger);SetCraftWorkArea(digger);
        Check(MovePossession(digger.Id,PossessionPlace.RightHand),"Controlled digging-stick fixture occupies an actual inventory hand");
        Note("One usable digging stick supplied as a controlled tool fixture; food must come from an actual placed, currently harvestable local plant. No pre-grown stand or date advance.");
        try
        {
            var sources=scatterChunks.Values.Where(c=>c.Roots!=null).SelectMany(c=>c.Source.Instances).Where(p=>(p.Kind==ScatterKind.Herb||p.Kind==ScatterKind.MidPlant)&&!CollectedRock(p)&&!CampClearedPlant(p)).OrderBy(p=>HumanDistance(p.Position,Position)).Take(100).ToArray();
            ScatterInstance source=default;ForageProduct product=null;Vector3 plantingPoint=default;double standX=0,standZ=0;
            foreach(var plant in sources)
            {
                TerrainMapViewport.Degrees(plant.Position,out double latitude,out _);
                var candidate=NpcPlantProducts(plant).FirstOrDefault(p=>(p.Kind==PossessionKind.EdibleRoot||p.Kind==PossessionKind.Berries)&&p.Available(skyYear,latitude,CurrentWeather.TemperatureC)&&WildPlantPatches.Viable(Foraging.Gather(p,plant.Position)));
                if(candidate==null)continue;var probe=Foraging.Gather(candidate,plant.Position);
                TerrainHandoff.Coordinates(frame,plant.Position,out double x,out double z);
                for(int i=0;i<12;i++)
                {
                    double a=i*Math.PI/6,px=x+Math.Sin(a)*3.5,pz=z+Math.Cos(a)*3.5;var at=frame.Position(px,pz);
                    if(WildPlantPatches.PlantReason(probe,WildSite(at)).Length>0||WildPatchSpace(at).Length>0)continue;
                    double sx=px,sz=pz-1.6;var footing=walkingPatch.Sample(frame.Position(sx,sz));if(footing.Underwater||Math.Abs(CampFloor(sx,sz)-CampFloor(px,pz))>.4)continue;
                    motion.Place(sx,sz,CampFloor(sx,sz));PreparePlayerSolids();Aim(new Vector3((float)(px-originX),(float)CampFloor(px,pz),(float)(pz-originZ)));
                    if(PlayerWildPlantReason(probe).Length>0)continue;
                    CampGround(out plantingPoint,out _,true);standX=sx;standZ=sz;source=plant;product=candidate;break;
                }
                if(product!=null)break;yield return null;
            }
            Check(product!=null,"An actual local edible plant and unobstructed moist planting site are available");
            TerrainHandoff.Coordinates(frame,source.Position,out double sourceX,out double sourceZ);motion.Place(sourceX+.6,sourceZ,CampFloor(sourceX+.6,sourceZ));PreparePlayerSolids();UpdateHumans();UpdateCamera();natureRefreshAt=0;RefreshNatureSources();
            var natural=natureSources.FirstOrDefault(p=>p.Plant.Id==source.Id);Check(natural!=null,"The selected placed plant resolves through ordinary nearby nature interaction");
            var obtainable=natural.Products.First(p=>p.Kind==product.Kind);Check(ForageReady(natural,obtainable,out var forageReason),"The actual source is in reach, in season and not depleted: "+forageReason);
            var ids=new HashSet<string>(Inventory.Items.Select(p=>p.Id));GatherPlant(natural,obtainable);if(worldToolWork!=null)yield return WorkDone("gathering viable roots");
            var propagules=Inventory.Items.SingleOrDefault(p=>!ids.Contains(p.Id)&&p.PropaguleViable&&p.FoodSpecies==product.Species);
            Check(propagules!=null&&WildPlantPatches.Viable(propagules)&&!ForageReady(natural,obtainable,out _),"Ordinary gathering produces viable species-specific food and depletes that source for this year");
            Check(Inventory.AtHand(PossessionPlace.LeftHand)==propagules||MovePossession(propagules.Id,PossessionPlace.LeftHand),"The actual gathered propagules can be held beside the digging stick");
            motion.Place(standX,standZ,CampFloor(standX,standZ));PreparePlayerSolids();Aim(plantingPoint);RefreshInventoryNearby(true);
            Check(PlayerWildPlantReason(propagules).Length==0,"The normal food-context planting action admits the aimed site");
            SetInventoryOpen(true);inventoryContext=new NearbyPossession{Item=propagules};inventoryMenuAt=new Vector2(Screen.width*.63f,Screen.height*.18f);yield return Shot("wild-plant-propagules");inventoryContext=null;SetInventoryOpen(false);Aim(plantingPoint);
            var before=new HashSet<string>(Camp.Objects.Select(c=>c.Id));double mass=propagules.MassKg,plantingMass=WildPlantPatches.PlantingMass(propagules);
            BeginWildPlantPatch(propagules);Check(worldToolWork!=null&&worldToolWork.Tool==digger,"The ordinary planting action starts real digging-stick work");yield return WorkDone("planting the gathered propagules");
            var patch=Camp.Objects.SingleOrDefault(c=>!before.Contains(c.Id)&&c.Kind==CampKind.WildPlantPatch&&c.NpcGroup==0);
            Check(patch!=null&&Math.Abs(mass-propagules.MassKg-plantingMass)<1e-8,"Completed player work consumes exactly the actual planted food portion");
            Check(patch.WildPlants.Founder.FoodSpecies==product.Species&&patch.WildPlants.Founder.PlantMorphologyCode==propagules.PlantMorphologyCode&&patch.Materials.Count==0,"The local stand retains actual species/morphology without refundable duplicate planting stock");
            campUpdateAt=0;UpdateCamp();Check(campVisuals.TryGetValue(patch.Id,out var visual),"The planted stand enters ordinary camp rendering");
            var meshes=visual.Root.GetComponentsInChildren<MeshFilter>().Where(f=>f.sharedMesh!=null&&f.sharedMesh.name=="Camp Wild plant stand").ToArray();
            Check(meshes.Length>0&&meshes.Sum(m=>m.sharedMesh.vertexCount)>100&&meshes.Any(m=>m.sharedMesh.bounds.size.x>.5f&&m.sharedMesh.bounds.size.z>.5f),"Actual regional flora geometry forms a dispersed natural stand across the patch");
            var target=visual.Root.transform.localPosition+Vector3.up*.1f;Aim(target);Check(AimedCamp(out _)==patch&&WildPatchPrompt(patch).Contains("[E]"),"The rendered patch is aimable within player reach and exposes its ordinary E prompt");
            Check(TryCampInteract(float.MaxValue)&&campMenu==patch,"The ordinary E interaction path opens this exact patch's tending menu");yield return Shot("wild-plant-patch-menu");campMenu=null;CaptureMouse();
            var session=new PlaySession();StorePlayer(session);var loaded=WorldJson.Read<PlaySession>(WorldJson.Write(session));loaded.Validate();var saved=loaded.Camp.Objects.Single(c=>c.Id==patch.Id);
            Check(saved.WildPlants.Founder.FoodSpecies==product.Species&&Math.Abs(saved.WildPlants.GrowingDays-patch.WildPlants.GrowingDays)<1e-9&&Math.Abs(loaded.Inventory.Find(propagules.Id).MassKg-propagules.MassKg)<1e-9,"Full current session round-trip preserves this planting, growth clock and consumed inventory mass");
            File.WriteAllText(Path.Combine(output,"wild-plant-patch-save.json"),WorldJson.Write(saved));
            int index=Camp.Objects.IndexOf(patch);InvalidateCampVisual(patch);Camp.Objects[index]=saved.Copy();patch=Camp.Objects[index];campUpdateAt=0;UpdateCamp();Aim(target);
            Check(Camp.Objects.Count(c=>c.Id==patch.Id)==1&&campVisuals.ContainsKey(patch.Id)&&AimedCamp(out _)==patch,"Reloaded saved patch re-creates one aimable native stand with the same identity");
            landscapeReviewCamera=campVisuals[patch.Id].Root.transform.localPosition+new Vector3(2.2f,1.3f,2.2f);landscapeReviewRotation=Quaternion.LookRotation(target-landscapeReviewCamera.Value,Vector3.up);UpdateCamera();yield return Shot("wild-plant-natural-stand");
        }
        finally{campMenu=null;inventoryContext=null;SetInventoryOpen(false);CancelWorldToolWork();PlayerRules.Settings.ItemCraftingTimeMultiplier=previousMultiplier;PlayerRules.Mode=previousMode;ApplyPlayerMode();paused=wasPaused;landscapeReviewCamera=null;UpdateCamera();}
    }
}
