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
    public IEnumerator CheckMesolithicDogsFlow(string output,List<string> report)
    {
        void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);report.Add("PASS "+message);Debug.Log("MESOLITHIC DOG PASS "+message);}
        void Note(string message){report.Add("FIXTURE "+message);Debug.Log("MESOLITHIC DOG FIXTURE "+message);}
        bool wasPaused=paused;Animal dog=null;InitializeInventory();SetInventoryOpen(false);paused=false;landscapeReviewCamera=null;
        double until=Time.unscaledTimeAsDouble+20;
        while(!animals.Values.Any(a=>a.Dog!=null&&!a.Dog.Owned&&!a.Dead)&&Time.unscaledTimeAsDouble<until)yield return null;
        dog=animals.Values.Where(a=>a.Dog!=null&&!a.Dog.Owned&&!a.Dead).OrderBy(a=>HumanDistance(a.Planet,Position)).FirstOrDefault();
        if(dog==null)
        {
            LoadDogRecords();var pending=localDogs.Values.FirstOrDefault(d=>!d.Owned&&!d.Dead&&HumanDistance(d.Position,Position)<450);
            if(pending==null)
            {
                long band=livingGroups.Values.OrderBy(g=>HumanDistance(g.Anchor,Position)).Select(g=>g.Situation.Band.Id).FirstOrDefault();if(band<=0)band=long.MaxValue-17;
                pending=CompanionDogs.SettlementDog(sourceWorld.Recipe.Seed,band,0,frame.Position(motion.X+4,motion.Z));localDogs[pending.Id]=pending;
                Note("No naturally admitted settlement dog was available here; controlled deterministic socialized settlement-dog record, admitted through normal fauna model loading.");
            }
            else Note("Naturally generated settlement dog record was awaiting its approved runtime model.");
            ulong pendingId=pending.Id;dogsAt=0;UpdateLocalDogs();until=Time.unscaledTimeAsDouble+90;
            while(!animals.TryGetValue(pendingId,out dog)&&Time.unscaledTimeAsDouble<until)yield return null;
        }
        else Note("Naturally admitted settlement dog from band "+dog.Dog.Settlement+" at "+dog.Planet+".");
        Check(dog!=null&&dog.Dog.Socialized&&dog.Model.Asset.Slug=="wolf","Socialized settlement dog loads the approved animated animal asset");paused=true;
        void Aim()
        {
            motion.Place(dog.X-2.1,dog.Z,SurfaceGround(dog.X-2.1,dog.Z));motion.Flying=false;
            var eye=new Vector3((float)(motion.X-originX),(float)motion.Y,(float)(motion.Z-originZ));var target=transform.InverseTransformPoint(dog.Renderer.bounds.center);
            landscapeReviewCamera=eye;landscapeReviewRotation=Quaternion.LookRotation(target-eye,Vector3.up);UpdateCamera();Physics.SyncTransforms();
        }
        try
        {
            var held=Inventory.AtHand(PossessionPlace.RightHand);if(held!=null){Check(Inventory.Move(held.Id,PossessionPlace.Ground,"",0,0,false,out _),"Controlled fixture sets aside the held item without deleting it");held.Position=Position;}
            var food=PortableTechnology.Create(PossessionKind.RawMeat,Position);food.MassKg=1;food.OwnerPerson=PlayerPropertyKey;Inventory.Items.Add(food);Check(Inventory.Hold(food.Id,out _),"Controlled food fixture is actually held in a valid inventory hand");
            Note("Controlled 1kg player-owned meat fixture; clock advanced 12.1 real-equivalent seconds between portions while the scene is held for precise aiming.");
            dog.Speed=dog.TargetSpeed=0;dog.Fade=1;UpdateAnimal(dog,0);Aim();
            Check(AimedDog(float.MaxValue,out _)==dog&&DogPrompt(float.MaxValue)?.Contains("[E]")==true,"Actual posed dog is aimable within player reach and exposes the ordinary E prompt");
            double mass=food.MassKg,trust=dog.Dog.Trust;Check(TryDogInteract(float.MaxValue,false),"Ordinary E interaction reaches settlement-dog feeding");
            Check(Math.Abs(mass-food.MassKg-.1)<1e-8&&dog.Dog.Trust>trust,"Feeding consumes an actual inventory portion and earns trust");
            mass=food.MassKg;TryDogInteract(float.MaxValue,true);Check(food.MassKg==mass,"Repeated feed input respects the actual eating cooldown");
            for(int i=0;i<3&&dog.Dog.Trust<CompanionDogs.BefriendTrust;i++)
            {PlayerRules.SolarDays+=(CompanionDogs.FeedIntervalSeconds+.1)/(PlayerRules.Settings.RealMinutesPerDay*60);Aim();TryDogInteract(float.MaxValue,false);}
            Aim();TryDogInteract(float.MaxValue,false);Check(dog.Dog.OwnerPerson==PlayerPropertyKey&&dog.Dog.Order==CompanionDogOrder.Follow,"Earned trust allows the ordinary E path to acquire a following companion");
            double startX=dog.X,startZ=dog.Z,tx=0,tz=0;bool clear=false;
            for(int i=0;i<16&&!clear;i++)
            {
                double a=i*Math.PI/8;tx=startX+Math.Sin(a)*10;tz=startZ+Math.Cos(a)*10;
                var sample=walkingPatch.Sample(frame.Position(tx,tz));var start=dog.Renderer.bounds.center;var localStart=transform.InverseTransformPoint(start);var end=transform.TransformPoint(new Vector3((float)(tx-originX),localStart.y+(float)(SurfaceGround(tx,tz)-dog.GroundY),(float)(tz-originZ)));
                clear=!sample.Underwater&&Math.Abs(SurfaceGround(tx,tz)-dog.GroundY)<.35&&TraceCombatObstacle(new Ray(start,(end-start).normalized),10,checkGround:false)==null;
            }
            Check(clear,"A dry, unobstructed ordinary movement route is available beside the encountered dog");
            motion.Place(tx,tz,SurfaceGround(tx,tz));heading=0;landscapeReviewCamera=null;UpdateCamera();double initialGap=HumanDistance(dog.Planet,Position);until=Time.unscaledTimeAsDouble+12;
            while(HumanDistance(dog.Planet,Position)>4.5&&Time.unscaledTimeAsDouble<until){UpdateAnimal(dog,Math.Min(.05f,Time.unscaledDeltaTime));yield return null;}
            Check(Math.Sqrt(Math.Pow(dog.X-startX,2)+Math.Pow(dog.Z-startZ,2))>3&&HumanDistance(dog.Planet,Position)<initialGap-3,"Companion actually walks toward its player through normal animal movement and clips");
            Aim();Check(TryDogInteract(float.MaxValue,false)&&dog.Dog.Order==CompanionDogOrder.Stay,"Ordinary E switches the companion to stay");
            // First allow normal braking/arrival at the actual stay anchor.
            until=Time.unscaledTimeAsDouble+3;while(Time.unscaledTimeAsDouble<until){UpdateAnimal(dog,Math.Min(.05f,Time.unscaledDeltaTime));yield return null;}
            double stayX=dog.X,stayZ=dog.Z;motion.Place(dog.X+9,dog.Z,SurfaceGround(dog.X+9,dog.Z));landscapeReviewCamera=null;UpdateCamera();until=Time.unscaledTimeAsDouble+4;
            while(Time.unscaledTimeAsDouble<until){UpdateAnimal(dog,Math.Min(.05f,Time.unscaledDeltaTime));yield return null;}
            Check(Math.Sqrt(Math.Pow(dog.X-stayX,2)+Math.Pow(dog.Z-stayZ,2))<.5,"A staying companion holds position while its player moves away");
            Aim();TryDogInteract(float.MaxValue,false);Check(dog.Dog.Order==CompanionDogOrder.Follow,"Ordinary E asks the waiting companion to follow again");
            var session=new PlaySession();StorePlayer(session);var loaded=WorldJson.Read<PlaySession>(WorldJson.Write(session));loaded.Validate();ulong id=dog.Spawn.Id;var record=loaded.Dogs.Dogs.Single(d=>d.Id==id);
            Check(record.OwnerPerson==PlayerPropertyKey&&record.Order==CompanionDogOrder.Follow&&record.Coat==dog.Coat&&HumanDistance(record.Position,dog.Planet)<.05,"Full session round-trip retains dog ownership, order, coat and actual position");File.WriteAllText(Path.Combine(output,"companion-dog-save.json"),WorldJson.Write(record));
            RemoveAnimal(id);PlayerRules.Dogs=loaded.Dogs.Copy();PlayerRules.Wildlife=loaded.Wildlife.Copy();wildlifeRecords=null;localDogs.Clear();dogsLoaded=false;dogsAt=0;paused=false;until=Time.unscaledTimeAsDouble+35;
            while(!animals.TryGetValue(id,out dog)&&Time.unscaledTimeAsDouble<until)yield return null;paused=true;
            Check(dog!=null&&dog.Dog.OwnerPerson==record.OwnerPerson&&dog.Dog.Order==record.Order&&dog.Coat==record.Coat&&dog.Dog.AppearanceSeed==record.AppearanceSeed&&dog.Dog.Mood==record.Mood&&Math.Abs(dog.Dog.Trust-record.Trust)<1e-6&&HumanDistance(dog.Planet,record.Position)<.3,"Reloaded saved state re-admits the same actual companion actor, mood and position");
            landscapeReviewCamera=dog.Root.transform.localPosition+new Vector3(3,1.5f,3);landscapeReviewRotation=Quaternion.LookRotation(transform.InverseTransformPoint(dog.Renderer.bounds.center)-landscapeReviewCamera.Value,Vector3.up);UpdateCamera();
            paused=false;UpdateCamera();until=Time.unscaledTimeAsDouble+5;while(dog.Fade<.999f&&Time.unscaledTimeAsDouble<until)yield return null;for(int i=0;i<12;i++)yield return null;yield return new WaitForEndOfFrame();var image=ScreenCapture.CaptureScreenshotAsTexture();File.WriteAllBytes(Path.Combine(output,"dog-companion.png"),image.EncodeToPNG());Destroy(image);
        }
        finally{paused=wasPaused;landscapeReviewCamera=null;UpdateCamera();}
    }
}
