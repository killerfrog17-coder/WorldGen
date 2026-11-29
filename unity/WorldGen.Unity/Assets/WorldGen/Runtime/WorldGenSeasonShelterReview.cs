using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    public IEnumerator CheckSeasonShelterSnow(string output,List<string> report)
    {
        void Check(bool good,string why){if(!good)throw new InvalidOperationException("SHELTER SNOW "+why);report.Add("PASS "+why);}
        var oldSurface=TestSurfaceWeatherOverride;var oldMode=Mode;bool oldPaused=paused,oldFlying=motion.Flying;
        double oldX=motion.X,oldY=motion.Y,oldZ=motion.Z;float oldHeading=heading,oldPitch=pitch;
        var oldCamera=landscapeReviewCamera;var oldRotation=landscapeReviewRotation;CampObject shelter=null;
        IEnumerator Photo(string name,Vector3 camera,Vector3 focus)
        {
            // Spectator photograph only. Terrain and its snow displacement remain
            // enabled so roof-bridging or interior snow errors remain visible.
            landscapeReviewCamera=camera;landscapeReviewRotation=Quaternion.LookRotation(focus-camera,Vector3.up);UpdateCamera();RefreshWanted();
            double deadline=Time.realtimeSinceStartupAsDouble+45;
            while((!NearReady||StreamingFogDistance<96||!SnowShelterGeometryReady)&&!SnowShelterGeometryLimited&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            Check(NearReady&&StreamingFogDistance>=96,"Shelter subject is resident beyond its32m extent plus64m normal loading-fog margin");
            Check(SnowShelterGeometryReady&&!SnowShelterGeometryLimited,"Local roof-adjacent snow geometry is ready within its work/memory caps");
            yield return new WaitForSecondsRealtime(.25f);
            report.Add(name+" "+SnowShelterGeometryReceipt(camera.x+originX,camera.z+originZ));
            report.Add(name+" forward "+SnowShelterGeometryReceipt(focus.x+originX,focus.z+originZ));
            File.WriteAllLines(Path.Combine(output,"shelter-review.txt"),report);
            Capture(Path.Combine(output,name+".png"));
        }
        try
        {
            SetInventoryOpen(false);paused=true;PlayerRules.Mode=GameMode.Creative;ApplyPlayerMode();
            TestSurfaceWeatherOverride=new WeatherSurfaceEstimate(0,0,0,0);
            var plan=CampBlueprints.Create(CampDesign.RidgeTent,4,4,CampCover.Hide);Vector3 admitted=default;bool found=false;string reason="";
            // The normal placement contract rejects water, steep terrain, trees,
            // rocks and existing buildings. Nothing is cleared to admit this fixture.
            for(int i=0;i<96&&!found;i++)
            {
                double a=i*2.399963229728653,r=10+Math.Sqrt(i)*6,x=oldX+Math.Sin(a)*r,z=oldZ+Math.Cos(a)*r;
                admitted=new Vector3((float)(x-originX),(float)CampFloor(x,z),(float)(z-originZ));
                found=BlueprintSite(plan,admitted,0,out reason);
            }
            Check(found,"Ordinary BlueprintSite admits one4x4 ridge tent on bare ground: "+reason);
            shelter=new CampObject{Kind=CampKind.Blueprint,Position=frame.Position(admitted.x+originX,admitted.z+originZ),Blueprint=plan,LastSimulatedSeconds=Camp.SimulatedSeconds};
            Camp.Objects.Add(shelter);
            int budget=CampBlueprints.Components(plan).Count*4+8;
            while(!CampBlueprints.Complete(plan)&&budget-->0)BuildBlueprintPart(shelter);
            Check(CampBlueprints.Complete(plan),"Ordinary creative BuildBlueprintPart completes every shelter component");
            campUpdateAt=0;UpdateCamp();Physics.SyncTransforms();
            Check(campVisuals.TryGetValue(shelter.Id,out var visual)&&visual.Root.GetComponent<MeshCollider>()!=null,"The completed shelter has real rendered geometry and collision");
            var center=BlueprintOrigin(shelter);double cx=center.x+originX,cz=center.z+originZ;
            yield return Photo("03c0-shelter-dry-interior",center+new Vector3(0,.95f,-.8f),center+new Vector3(0,.35f,1.9f));
            landscapeReviewCamera=oldCamera;landscapeReviewRotation=oldRotation;UpdateCamera();
            double bare=Ground(cx,cz);motion.Place(cx,cz,SurfaceGround(cx,cz));PreparePlayerSolids();
            double drySupport=PlayerSolidGround(cx,cz);
            TestSurfaceWeatherOverride=oldSurface??new WeatherSurfaceEstimate(300,4,.65,0,250,.35,1,.35,0,0);
            Check(WeatherSurface.SnowDepthM>=1,"Fixture snow remains metre-scale around the completed shelter");
            nextSnowShelterAt=0;UpdateSnowShelters();
            Check(SnowShelterCount>=1&&SnowShelterExposure(cx,cz,bare)==0,"Completed roof excludes snowfall at the bare interior centre");
            double ox=cx+8,oz=cz,outsideBare=Ground(ox,oz);
            Check(SnowShelterExposure(ox,oz,outsideBare)==1&&SnowSupportOffset(ox,oz,outsideBare)>.5,"Outside ground remains exposed with deep snow support");
            double snowySupport=PlayerSolidGround(cx,cz);
            Check(Math.Abs(snowySupport-drySupport)<.02&&SnowSupportOffset(cx,cz,bare)==0,"The indoor walking support stays at its dry floor instead of rising1.2m");
            motion.Place(cx,cz,drySupport);paused=false;
            for(int i=0;i<15;i++){PreparePlayerSolids();motion.Move(1d/60,0,0,0,0,0,false,false,PlayerSolidGround,walk:true);}
            paused=true;
            Check(motion.Grounded&&Math.Abs(PlayerFeet().y-drySupport)<.03,"The actual grounded player motor remains supported on the bare indoor floor");
            report.Add("Shelter fixture: genuine completed ridge tent, process-only dry construction then restored snow; CPU bare="+bare.ToString("F3",CultureInfo.InvariantCulture)+" dry support="+drySupport.ToString("F3",CultureInfo.InvariantCulture)+" snowy support="+snowySupport.ToString("F3",CultureInfo.InvariantCulture)+". Following images are spectator photographs; no terrain hidden.");
            // Keep the player's body outside both photographs rather than hiding
            // any shelter, ground or scene geometry to obtain a clean result.
            motion.Place(oldX,oldZ,SurfaceGround(oldX,oldZ),fly:true,aboveGround:3.2);
            yield return Photo("03c-shelter-snow-exterior",center+new Vector3(6.5f,4.2f,7),center+Vector3.up*1.1f);
            yield return Photo("03d-shelter-snow-interior",center+new Vector3(0,.95f,-.8f),center+new Vector3(0,.35f,1.9f));
            report.Add("Local roof geometry: added vertices="+SnowShelterGeometryAddedVertices+"; last background build="+SnowShelterGeometryLastBuildMs.ToString("F2",CultureInfo.InvariantCulture)+"ms; original terrain height/material samples reused.");
        }
        finally
        {
            if(shelter!=null){Camp.Objects.Remove(shelter);InvalidateCampVisual(shelter);}
            TestSurfaceWeatherOverride=oldSurface;nextSnowShelterAt=0;UpdateSnowShelters();
            PlayerRules.Mode=oldMode;ApplyPlayerMode();motion.X=oldX;motion.Y=oldY;motion.Z=oldZ;motion.Flying=oldFlying;
            heading=oldHeading;pitch=oldPitch;paused=oldPaused;landscapeReviewCamera=oldCamera;landscapeReviewRotation=oldRotation;ResetFootsteps();UpdateCamera();RefreshWanted();
        }
    }
}
