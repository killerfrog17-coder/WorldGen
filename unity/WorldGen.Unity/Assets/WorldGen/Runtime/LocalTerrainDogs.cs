using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    CompanionDogState Dogs=>PlayerRules.Dogs??(PlayerRules.Dogs=new CompanionDogState());
    readonly Dictionary<ulong,CompanionDog> localDogs=new Dictionary<ulong,CompanionDog>();
    double dogsAt;bool dogsLoaded;
    void LoadDogRecords()
    {
        if(dogsLoaded)return;dogsLoaded=true;
        foreach(var dog in Dogs.Dogs)localDogs[dog.Id]=dog;
    }
    void SaveDog(CompanionDog dog)
    {if(!Dogs.Dogs.Any(d=>d.Id==dog.Id))Dogs.Dogs.Add(dog);}
    void CaptureDog(Animal animal)
    {
        var dog=animal.Dog;if(dog==null)return;
        dog.Position=animal.Planet;dog.Heading=animal.Heading;dog.Coat=animal.Coat;dog.Dead|=animal.Dead;
        if(dog.Owned||dog.LastFedSolarDay>=0||dog.Dead||animal.Health<animal.MaximumHealth||wildlifeRecords?.ContainsKey(dog.Id)==true)SaveDog(dog);
    }
    void CaptureDogs(){foreach(var animal in animals.Values)CaptureDog(animal);}
    static FaunaPrototypeProfile DogProfile(FaunaPrototypeProfile wolf,CompanionDog dog)
    {
        var profile=new FaunaPrototypeProfile{slug=wolf.slug,name="Settlement dog",bundle=wolf.bundle,medium="ground",lengthM=wolf.lengthM*dog.SizeScale,
            walkMps=wolf.ClipSpeed("walk")*dog.SizeScale,runMps=wolf.ClipSpeed("run")*dog.SizeScale,radiusM=600};
        profile.PrepareLocomotion();return profile;
    }
    void UpdateLocalDogs()
    {
        LoadDogRecords();
        if(Time.unscaledTimeAsDouble<dogsAt)return;dogsAt=Time.unscaledTimeAsDouble+1;
        var wolf=animalProfiles.FirstOrDefault(p=>p.slug=="wolf");if(wolf==null)return;
        // Query only grounded, occupied local settlements; neither worldwide
        // dog populations nor individual offscreen schedules are simulated.
        var foragers=sourceWorld.Prehistory?.Foragers;
        if(foragers!=null)foreach(var group in livingGroups.Values.Where(g=>g.Grounded&&g.CampLoaded&&!g.TraceOnly&&g.Residents!=null&&
            (g.Situation.Phase==HumanCampPhase.Occupied||g.Situation.Phase==HumanCampPhase.SettingUp)&&HumanDistance(g.Anchor,Position)<450).OrderBy(g=>HumanDistance(g.Anchor,Position)).Take(4))
        {
            var band=group.Situation.Band;
            var cohort=foragers.Cohorts.FirstOrDefault(c=>c.Id==band.Cohort);if(cohort==null)continue;
            var stage=ForagerDevelopment.Classify(ForagerAdoption.Project(foragers,cohort));
            int count=CompanionDogs.SettlementCount(sourceWorld.Recipe.Seed,band.Id,band.Culture,band.District,stage);
            TerrainHandoff.Coordinates(frame,group.Anchor,out double hx,out double hz);
            for(int i=0;i<count;i++)
            {
                var generated=CompanionDogs.SettlementDog(sourceWorld.Recipe.Seed,band.Id,i,group.Anchor);
                if(localDogs.TryGetValue(generated.Id,out var known)){if(!known.Owned)known.Home=group.Anchor;continue;}
                double angle=(uint)generated.AppearanceSeed/(double)uint.MaxValue*Math.PI*2,distance=7+i*3;
                V point=frame.Position(hx+Math.Sin(angle)*distance,hz+Math.Cos(angle)*distance);
                var ground=walkingPatch.Sample(point);if(ground.Underwater||!double.IsNaN(ground.WaterSurfaceM)&&ground.WaterSurfaceM>ground.ElevationM+.03)continue;
                generated.Position=generated.StayPosition=point;localDogs.Add(generated.Id,generated);
            }
        }
        animalWanted.RemoveAll(s=>localDogs.ContainsKey(s.Id));
        foreach(var dog in localDogs.Values)
        {
            if(animals.TryGetValue(dog.Id,out var actor)){actor.Wanted=true;continue;}
            if(dog.Dead||HumanDistance(dog.Position,Position)>500||V.Dot(dog.Position,frame.Origin)<=0)continue;
            var sample=walkingPatch.Sample(dog.Position);if(sample.Underwater)continue;
            var habitat=sourceWorld.Ecology.Habitat[sample.Cell];
            // Clone the physical profile, keeping the approved wolf mesh,
            // collision skin, original clips and coats. No catalogue mutation.
            var profile=DogProfile(wolf,dog);
            uint hash=unchecked((uint)dog.AppearanceSeed);
            animalWanted.Add(new FaunaPrototypeSpawn{Id=dog.Id,Hash=hash,Profile=profile,Position=dog.Position,GroupHome=dog.Home,Taxon=-1,
                Region=sourceWorld.Ecology.Region[sample.Cell],CoatSeed=dog.AppearanceSeed,GroundM=sample.ElevationM,WaterM=sample.WaterSurfaceM,
                ColdC=habitat.ColdTenthsC/10d,Aridity=habitat.AridityMilli/1000d});
        }
        var retained=new HashSet<ulong>(Dogs.Dogs.Select(d=>d.Id));
        foreach(var id in localDogs.Where(p=>!animals.ContainsKey(p.Key)&&!retained.Contains(p.Key)&&HumanDistance(p.Value.Home,Position)>1200).Select(p=>p.Key).ToArray())localDogs.Remove(id);
    }
    void AttachLocalDog(Animal animal)
    {
        LoadDogRecords();if(!localDogs.TryGetValue(animal.Spawn.Id,out var dog))return;
        animal.Dog=dog;animal.Manual=false;animal.HomeX=animal.X;animal.HomeZ=animal.Z;
        var wolf=animalProfiles.First(p=>p.slug=="wolf");animal.Spawn.Profile=DogProfile(wolf,dog);
        animal.Root.transform.localScale=Vector3.one*(float)animal.Spawn.Profile.lengthM;
        double healthFraction=animal.Health/Math.Max(.001,animal.MaximumHealth);
        animal.MassKg=14+(dog.SizeScale-.7)*55;animal.MaximumHealth=ItemUseRules.HealthForMass(animal.MassKg);animal.Health=animal.MaximumHealth*healthFraction;
        animal.EffortProfile=ExertionProfile.Animal("wolf",animal.MassKg,"ground");
        animal.Behaviour=new WildlifeBehaviourProfile{Tier=WildlifeTrackingTier.Resident,NoticeM=45,TrackingM=600};
        animal.Root.name=dog.Owned?"Companion dog":"Settlement dog";
        animal.Heading=animal.TargetHeading=(float)dog.Heading;
        if(dog.Coat>=0)animal.Coat=Mathf.Clamp(dog.Coat,0,animal.Model.Asset.Variations.Length-1);
        dog.Coat=animal.Coat;animal.Props.SetFloat("_Coat",animal.Coat);
        // Companion intent never invokes wolf hunting/defensive attacks. Wild
        // animals keep their existing rules and may still threaten these dogs.
        animal.BehaviourAction="dog";animal.TargetSpeed=animal.Speed=0;animal.BehaviourAt=animal.Life+(animal.Spawn.Hash%11)*.035;
        AnimalRole(animal,"idle");
    }
    void UpdateDogIntent(Animal animal)
    {
        var dog=animal.Dog;if(animal.Life<animal.BehaviourAt)return;
        double elapsed=animal.LastPerception<=0?.5:Math.Max(0,animal.Life-animal.LastPerception);animal.LastPerception=animal.Life;
        animal.BehaviourAt=animal.Life+.45+(animal.Spawn.Hash%7)*.043;
        CompanionDogs.Advance(dog,elapsed);dog.Position=animal.Planet;dog.Heading=animal.Heading;dog.Dead=animal.Dead;
        animal.HuntTargetId=0;animal.NpcHuntTarget=0;animal.BehaviourAction="dog";
        Animal danger=null;double nearest=35;int probes=0;
        foreach(var other in NearbyAnimals(animal))
        {
            if(++probes>24)break;
            if(other.Dog!=null||other.Dead||other.Spawn.Profile.medium!="ground"||other.MassKg<15||!other.Behaviour.ThreatensPrey)continue;
            double distance=Math.Sqrt(Math.Pow(other.X-animal.X,2)+Math.Pow(other.Z-animal.Z,2));
            if(distance>=nearest||!AnimalSight(animal,other))continue;nearest=distance;danger=other;
        }
        if(danger!=null)
        {
            dog.Alertness=1;
            if(animal.Life>=animal.DogWarningAt){AnimalVoiceEvent(animal,"alert");animal.DogWarningAt=animal.Life+12;}
        }
        double tx,tz;
        if(animal.ThreatUntil>animal.Life)
        {tx=animal.X+(animal.X-animal.ThreatX)*3;tz=animal.Z+(animal.Z-animal.ThreatZ)*3;}
        else if(dog.Owned&&dog.Order==CompanionDogOrder.Follow)
        {
            // A little lateral separation prevents the dog occupying the
            // player's feet. Actual walking, turning and obstacles are reused.
            double side=(animal.Spawn.Hash&1)==0?1.5:-1.5,yaw=heading*Math.PI/180;
            tx=motion.X-Math.Sin(yaw)*2+Math.Cos(yaw)*side;tz=motion.Z-Math.Cos(yaw)*2-Math.Sin(yaw)*side;
        }
        else if(dog.Owned)TerrainHandoff.Coordinates(frame,dog.StayPosition,out tx,out tz);
        else
        {
            TerrainHandoff.Coordinates(frame,dog.Home,out tx,out tz);
            double phase=Math.Floor(animal.Life/14)+(animal.Spawn.Hash%31),r=5+(animal.Spawn.Hash%4);
            tx+=Math.Sin(phase*2.39996)*r;tz+=Math.Cos(phase*2.39996)*r;
        }
        double gap=Math.Sqrt(Math.Pow(tx-animal.X,2)+Math.Pow(tz-animal.Z,2));
        if(gap<(dog.Owned?1.2:2))
        {
            animal.TargetSpeed=0;AnimalRole(animal,danger!=null?AvailableAnimalRole(animal,"alert","idle"):"idle");
            if(danger!=null)animal.TargetHeading=(float)(Math.Atan2(danger.X-animal.X,danger.Z-animal.Z)*180/Math.PI);
        }
        else
        {
            SetAnimalTravel(animal,tx,tz,gap>9);
            animal.TargetSpeed=(float)Math.Min(animal.TargetSpeed,gap>9?5.5:1.5);
            double ahead=animal.TargetHeading*Math.PI/180;
            var ground=walkingPatch.Sample(frame.Position(animal.X+Math.Sin(ahead)*2,animal.Z+Math.Cos(ahead)*2));
            if(ground.Underwater||!double.IsNaN(ground.WaterSurfaceM)&&ground.WaterSurfaceM>ground.ElevationM+.03){animal.TargetSpeed=0;AnimalRole(animal,"idle");}
        }
    }
    Animal AimedDog(float maximum,out float distance)
    {
        distance=Math.Min(maximum,3.5f);Animal target=null;var ray=new Ray(view.transform.position,view.transform.forward);
        foreach(var animal in animals.Values)
        {
            if(animal.Dog==null||animal.Dead||animal.Retired||animal.Fade<.5f||!animal.Renderer.enabled||!animal.Renderer.bounds.IntersectRay(ray,out float entry)||entry>distance)continue;
            if(!AnimalSurface(animal).Raycast(ray,PosedAnimal(animal),animal.Parts,distance,out float hit,out _,out _,out _))continue;
            if(TraceCombatObstacle(ray,Math.Max(0,hit-.05f),checkGround:false)!=null)continue;
            target=animal;distance=hit;
        }
        return target;
    }
    string DogPrompt(float maximum)
    {
        var animal=AimedDog(maximum,out _);if(animal==null)return null;campPromptRestricted=false;var dog=animal.Dog;
        if(dog.Owned)return "Dog · "+dog.Mood+" · "+(dog.Order==CompanionDogOrder.Follow?"Stay":"Follow")+" [E] · Feed [Shift+E]";
        return "Settlement dog · "+dog.Mood+" · "+(dog.Trust>=CompanionDogs.BefriendTrust?"Befriend [E]":"Offer meat/fish [E]");
    }
    Possession DogFood()
    {
        var held=Inventory.QuickHeld;if(CompanionDogs.Food(held)&&PlayerMayTake(held))return held;
        return Inventory.Items.FirstOrDefault(p=>Inventory.Carried(p)&&PlayerMayTake(p)&&CompanionDogs.Food(p));
    }
    bool FeedDog(Animal animal,out string message)
    {
        var food=DogFood();
        if(!CompanionDogs.Feed(animal.Dog,food,PlayerRules.SolarDays,PlayerRules.Settings.RealMinutesPerDay*60,out double amount,out message))return false;
        SaveDog(animal.Dog);AnimalRole(animal,AvailableAnimalRole(animal,"eat","idle"));animal.TargetSpeed=0;animal.BehaviourAt=animal.Life+2;
        if(food.MassKg<=1e-8)Inventory.Items.Remove(food);inventoryNearbyAt=0;RenderInventoryPreview();
        message="You feed the dog "+amount.ToString("0.##")+" kg of "+food.Name.ToLowerInvariant()+". "+(animal.Dog.Trust>=CompanionDogs.BefriendTrust&&!animal.Dog.Owned?"It trusts you; press E to befriend it.":"The dog settles beside you.");return true;
    }
    bool TryDogInteract(float maximum,bool feed)
    {
        var animal=AimedDog(maximum,out _);if(animal==null)return false;
        string message;bool success;bool feeding=feed||!animal.Dog.Owned&&animal.Dog.Trust<CompanionDogs.BefriendTrust;
        if(feeding)success=FeedDog(animal,out message);
        else if(!animal.Dog.Owned)
        {success=CompanionDogs.Befriend(animal.Dog,PlayerPropertyKey,out message);if(success){SaveDog(animal.Dog);message="The dog joins you. E asks it to stay or follow; Shift+E offers food.";}}
        else
        {var order=animal.Dog.Order==CompanionDogOrder.Follow?CompanionDogOrder.Stay:CompanionDogOrder.Follow;CaptureDog(animal);success=CompanionDogs.Command(animal.Dog,PlayerPropertyKey,order);message=success?(order==CompanionDogOrder.Stay?"Your dog stays here.":"Your dog follows you."):"This dog is someone else's companion.";}
        if(!feeding)animal.BehaviourAt=Math.Min(animal.BehaviourAt,animal.Life+.1);InventoryFeedback(message);return true;
    }
    PlayCommandResult ExecuteDogCommand(string[] words)
    {
        const string help="Look at a settlement dog within reach: E offers food/befriends; owned dog E switches follow/stay, Shift+E feeds. /dog status|feed|befriend|follow|stay";
        if(words.Length==1)return new PlayCommandResult(true,help);
        if(words.Length!=2)return new PlayCommandResult(false,help);
        var animal=AimedDog(float.MaxValue,out _);if(animal==null)return new PlayCommandResult(false,"Look at a socialized settlement dog within 3.5 metres. Wild wolves cannot be befriended.");
        string action=words[1].ToLowerInvariant(),message="";bool ok;
        if(action=="status")return new PlayCommandResult(true,(animal.Dog.Owned?"Companion":"Settlement dog")+" · "+animal.Dog.Mood+" · trust "+(animal.Dog.Trust*100).ToString("0")+"% · "+animal.Dog.Order);
        if(action=="feed")ok=FeedDog(animal,out message);
        else if(action=="befriend"){ok=CompanionDogs.Befriend(animal.Dog,PlayerPropertyKey,out message);if(ok){SaveDog(animal.Dog);message="The dog joins you and follows.";}}
        else if(action=="follow"||action=="stay")
        {CaptureDog(animal);ok=CompanionDogs.Command(animal.Dog,PlayerPropertyKey,action=="follow"?CompanionDogOrder.Follow:CompanionDogOrder.Stay);message=ok?"Your dog will "+action+".":"Befriend this dog before giving orders.";}
        else return new PlayCommandResult(false,help);
        if(action!="feed")animal.BehaviourAt=animal.Life;return new PlayCommandResult(ok,message);
    }
}
