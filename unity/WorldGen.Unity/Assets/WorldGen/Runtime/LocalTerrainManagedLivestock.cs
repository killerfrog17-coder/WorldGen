using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    ManagedLivestockState Livestock=>PlayerRules.Livestock??(PlayerRules.Livestock=new ManagedLivestockState());
    sealed class ManagedAnimalBinding{public ManagedHerd Herd;public ManagedLivestockLot Lot;public double RenderedMassKg;}
    readonly Dictionary<ulong,ManagedAnimalBinding> managedAnimalIndex=new Dictionary<ulong,ManagedAnimalBinding>();
    readonly HashSet<ulong> managedAcquired=new HashSet<ulong>(),managedAttached=new HashSet<ulong>();
    ManagedLivestockState managedIndexedState;int managedIndexedHerds=-1,managedIndexedFounders=-1;ulong managedIndexedBirths;
    bool managedIndexDirty=true;double managedLivestockAt;
    const int ManagedSceneBudget=12,ManagedHerdSceneBudget=6;
    void InvalidateManagedLivestock()=>managedIndexDirty=true;
    void EnsureManagedLivestockIndex()
    {
        var state=Livestock;
        if(!managedIndexDirty&&ReferenceEquals(state,managedIndexedState)&&managedIndexedHerds==state.Herds.Count&&managedIndexedFounders==state.AcquiredFounders.Count&&managedIndexedBirths==state.BirthSequence)return;
        managedAnimalIndex.Clear();managedAcquired.Clear();foreach(var id in state.AcquiredFounders)managedAcquired.Add(id);
        // At most64 local herds of64 stock, never a world population index.
        foreach(var herd in state.Herds)foreach(var lot in herd.Stock)for(int i=0;i<lot.Count;i++)managedAnimalIndex.Add(lot.FirstId+(ulong)i*(ulong)lot.IdStep,new ManagedAnimalBinding{Herd=herd,Lot=lot});
        managedIndexedState=state;managedIndexedHerds=state.Herds.Count;managedIndexedFounders=state.AcquiredFounders.Count;managedIndexedBirths=state.BirthSequence;managedIndexDirty=false;
    }
    bool ManagedLivestockId(ulong id){EnsureManagedLivestockIndex();return managedAnimalIndex.ContainsKey(id);}
    bool ManagedBornId(ulong id)=>ManagedLivestock.BornIdentity(id)&&(id&ManagedLivestock.SequenceMask)>0&&(id&ManagedLivestock.SequenceMask)<=Livestock.BirthSequence;
    bool ManagedWildlifeSuppressed(ulong id)
    {
        EnsureManagedLivestockIndex();if(managedAnimalIndex.ContainsKey(id))return true;
        // A slaughtered acquired founder may return only as its saved corpse,
        // never as a fresh procedural animal from the original wild proposal.
        return (managedAcquired.Contains(id)||ManagedBornId(id))&&!(wildlifeRecords!=null&&wildlifeRecords.TryGetValue(id,out var record)&&record.Dead);
    }
    bool ManagedPenClosed(ManagedHerd herd)=>FindManagedPen(herd) is CampObject pen&&!pen.Blueprint.GateOpen;
    bool ManagedHerdContained(ManagedHerd herd)=>ManagedPenClosed(herd)&&herd.Stock.All(lot=>ManagedPenContains(herd,animals.TryGetValue(lot.FirstId,out var animal)&&!animal.Dead?animal.Planet:lot.Snapshot?.Position??herd.Home));
    string ManagedRegionalSpecies(LivingGroup group)
    {
        var f=sourceWorld.Prehistory?.Foragers;int district=group?.Situation?.Band?.District??-1;
        if(f==null||district<0||district>=f.Districts.Length)return null;
        var ids=f.Districts[district].HerdTaxa;var taxa=ids.Where(id=>id>=0&&id<sourceWorld.Ecology.Taxa.Length).Select(id=>sourceWorld.Ecology.Taxa[id]).ToArray();
        var models=FaunaPrototypePlanner.BindProfiles(taxa,animalProfiles.Where(p=>ManagedLivestock.Profile(p.slug)!=null).ToArray());
        var biota=ForagerBiota.CurrentRegion(sourceWorld,f,district);
        return taxa.Where(t=>models.ContainsKey(t.Id)&&NativeLifePack.Domesticability(t.Traits)>=.15&&biota.Presence(t.Id)>.03)
            .OrderByDescending(t=>NativeLifePack.Domesticability(t.Traits)*biota.Presence(t.Id)).ThenBy(t=>t.Id).Select(t=>models[t.Id].slug).FirstOrDefault();
    }
    WildlifeIndividual ManagedAnimalSnapshot(Animal animal,bool skin)
    {
        managedAnimalIndex.TryGetValue(animal.Spawn.Id,out var binding);
        var saved=new WildlifeIndividual{Id=animal.Spawn.Id,Species=animal.Spawn.Profile.slug,Position=animal.Planet,Heading=animal.Heading,
            Health=animal.Health,MaximumHealth=animal.MaximumHealth,LastSeenDays=PlayerRules.SolarDays,Coat=animal.Coat,Manual=false,Taxon=-1,
            Parts=new[]{(int)animal.Parts.x,(int)animal.Parts.y,(int)animal.Parts.z,(int)animal.Parts.w},
            Exertion=animal.Exertion?.Copy(),Bleeding=animal.Bleeding?.Copy(),Awareness=animal.Awareness?.Copy(),
            ThreatPosition=frame.Position(animal.Awareness.LastX,animal.Awareness.LastZ),Morph=animal.Props.GetFloat("_Morph"),
            BloodMask=skin?animal.Blood?.Capture():binding?.Lot.Snapshot?.BloodMask};
        return saved;
    }
    bool CaptureManagedAnimal(Animal animal,bool skin)
    {
        EnsureManagedLivestockIndex();if(!managedAnimalIndex.TryGetValue(animal.Spawn.Id,out var binding))return false;
        var snapshot=ManagedAnimalSnapshot(animal,skin);
        if(animal.Dead)
        {
            if(ManagedLivestock.RecordLoss(binding.Herd,snapshot,out double mass))
            {animal.MassKg=mass;animal.MaximumHealth=ItemUseRules.HealthForMass(mass);}
            managedAttached.Remove(animal.Spawn.Id);managedIndexDirty=true;EnsureManagedLivestockIndex();
            return false; // The existing RememberAnimal path saves this corpse.
        }
        return ManagedLivestock.UpdateMaterialized(binding.Herd,snapshot,out _);
    }
    void CaptureManagedLivestock(bool skin=true)
    {EnsureManagedLivestockIndex();foreach(var animal in animals.Values)if(managedAnimalIndex.ContainsKey(animal.Spawn.Id))CaptureManagedAnimal(animal,skin);}
    bool RetireManagedLivestock(Animal animal)
    {
        EnsureManagedLivestockIndex();if(animal.Dead||!managedAnimalIndex.TryGetValue(animal.Spawn.Id,out var binding))return false;
        bool returned=ManagedLivestock.ReturnToStock(binding.Herd,ManagedAnimalSnapshot(animal,true),out _);
        managedAttached.Remove(animal.Spawn.Id);return returned;
    }
    static FaunaPrototypeProfile ManagedProfile(FaunaPrototypeProfile source,double mass)
    {
        double scale=Math.Pow(Math.Max(.001,mass)/ManagedLivestock.Profile(source.slug).AdultMassKg,1d/3);
        var profile=new FaunaPrototypeProfile{slug=source.slug,name="Managed "+source.name.ToLowerInvariant(),bundle=source.bundle,medium="ground",
            lengthM=source.lengthM*scale,walkMps=source.ClipSpeed("walk")*scale,runMps=source.ClipSpeed("run")*scale,radiusM=350};
        profile.PrepareLocomotion();profile.walkMps=source.walkMps*scale;profile.runMps=source.runMps*scale;return profile;
    }
    void ApplyManagedBody(Animal animal,double mass,WildlifeIndividual snapshot)
    {
        managedAnimalIndex.TryGetValue(animal.Spawn.Id,out var binding);
        bool resize=!animal.Spawn.Profile.name.StartsWith("Managed ",StringComparison.Ordinal)||Math.Abs(animal.MassKg-mass)>.001||Math.Abs((binding?.RenderedMassKg??animal.MassKg)-mass)>.001;
        animal.MassKg=mass;animal.MaximumHealth=snapshot.MaximumHealth;animal.Health=snapshot.Health;
        if(!resize)return;
        var source=animalProfiles.First(p=>p.slug==animal.Spawn.Profile.slug);animal.Spawn.Profile=ManagedProfile(source,mass);
        animal.Root.transform.localScale=Vector3.one*(float)animal.Spawn.Profile.lengthM;
        animal.NominalSpeed=Math.Max(.01f,(float)animal.Spawn.Profile.ClipSpeed(animal.Clip?.role??"walk"));
        animal.EffortProfile=ExertionProfile.Animal(source.slug,mass,"ground");
        if(binding!=null)binding.RenderedMassKg=mass;
    }
    void AttachManagedLivestock(Animal animal)
    {
        EnsureManagedLivestockIndex();ulong id=animal.Spawn.Id;
        if(!managedAnimalIndex.TryGetValue(id,out var binding))
        {
            // MaximumHealth is already saved by the ordinary animal path and
            // its mass relation is invertible for all supported livestock.
            if(animal.Dead&&(managedAcquired.Contains(id)||ManagedBornId(id)))
                ApplyManagedBody(animal,70*Math.Pow(animal.MaximumHealth/100,1/.55),new WildlifeIndividual{Health=0,MaximumHealth=animal.MaximumHealth});
            return;
        }
        var lot=binding.Lot;bool hadSnapshot=lot.Snapshot!=null;V admittedPosition=animal.Planet;float admittedHeading=animal.Heading;
        if(!lot.Materialized)
        {
            if(!ManagedLivestock.Materialize(binding.Herd,id,out _,out _))return;
            managedIndexDirty=true;EnsureManagedLivestockIndex();binding=managedAnimalIndex[id];lot=binding.Lot;
        }
        var saved=lot.Snapshot;if(!hadSnapshot){saved.Position=admittedPosition;saved.Heading=admittedHeading;}
        animal.Planet=saved.Position;TerrainHandoff.Coordinates(frame,saved.Position,out animal.X,out animal.Z);
        animal.HomeX=animal.X;animal.HomeZ=animal.Z;animal.GroundY=SurfaceGround(animal.X,animal.Z);
        animal.Heading=animal.TargetHeading=(float)saved.Heading;animal.Spawn.GroupId=0;animal.Spawn.Taxon=-1;animal.Manual=false;animal.Wanted=true;
        animal.Bleeding=saved.Bleeding?.Copy();animal.Exertion=saved.Exertion?.Copy()??new ExertionState();animal.Awareness=saved.Awareness?.Copy()??new WildlifeAwarenessState();
        animal.Coat=Mathf.Clamp(saved.Coat,0,animal.Model.Asset.Variations.Length-1);animal.Props.SetFloat("_Coat",animal.Coat);
        if(saved.Parts?.Length==4){animal.Parts=new Vector4(saved.Parts[0],saved.Parts[1],saved.Parts[2],saved.Parts[3]);animal.Props.SetVector("_Parts",animal.Parts);}
        ClearAnimalBlood(animal);if(saved.BloodMask!=null){animal.Blood=new WorldGenBloodCanvas(saved.BloodMask);BindAnimalBlood(animal);}
        ApplyManagedBody(animal,lot.BodyMassKg,saved);animal.Speed=animal.TargetSpeed=0;animal.NextDecision=animal.Life+1000;animal.BehaviourAt=animal.Life;
        animal.HuntTargetId=0;animal.NpcHuntTarget=0;animal.BehaviourAction="managed";animal.Root.name=animal.Spawn.Profile.name;AnimalRole(animal,"idle");managedAttached.Add(id);
        // The managed snapshot is authoritative while alive. It must not also
        // appear in saved wild admission/catch-up as an independent animal.
        Wildlife.Individuals.RemoveAll(r=>r.Id==id);wildlifeRecords?.Remove(id);
    }
    void SaveManagedCareDeath(ManagedLivestockLoss loss)
    {
        if(animals.TryGetValue(loss.Animal.Id,out var actor)&&!actor.Dead)
        {
            actor.MassKg=loss.CarcassMassKg;actor.MaximumHealth=ItemUseRules.HealthForMass(actor.MassKg);
            DamageAnimal(actor,actor.Health+1,actor.Renderer.bounds.center,Vector3.zero);return;
        }
        var corpse=loss.Animal.Copy();corpse.Health=0;corpse.MaximumHealth=ItemUseRules.HealthForMass(loss.CarcassMassKg);corpse.LastSeenDays=PlayerRules.SolarDays;
        InitializeWildlifeHealth();Wildlife.Individuals.RemoveAll(r=>r.Id==corpse.Id);Wildlife.Individuals.Add(corpse);wildlifeRecords[corpse.Id]=corpse;
    }
    void UpdateManagedLivestock()
    {
        if(!Ready||Time.unscaledTimeAsDouble<managedLivestockAt)return;managedLivestockAt=Time.unscaledTimeAsDouble+1;
        EnsureManagedLivestockIndex();CaptureManagedLivestock(false);
        foreach(var herd in Livestock.Herds)
        {
            herd.Contained=ManagedHerdContained(herd);
            foreach(var lot in herd.Stock.ToArray())if(lot.Materialized&&!animals.ContainsKey(lot.FirstId))
                ManagedLivestock.ReturnToStock(herd,lot.Snapshot,out _);
            if(!paused&&!mapOpen&&!ecologyOpen&&!CommandChatStopped)
            {
                double targetDay=Math.Max(herd.LastCalendarDay,LivingClock.CalendarDay);if(AdvanceNpcLivestockCare(herd,targetDay))continue;
                var result=ManagedLivestock.Advance(Livestock,herd,targetDay);
                if(result.Born>0||result.Lost>0){managedIndexDirty=true;EnsureManagedLivestockIndex();}
                foreach(var loss in result.MaterializedDeaths)SaveManagedCareDeath(loss);
            }
        }
        EnsureManagedLivestockIndex();
        foreach(var actor in animals.Values.Where(a=>!a.Dead&&managedAnimalIndex.ContainsKey(a.Spawn.Id)).ToArray())
        {
            if(HumanDistance(actor.Planet,Position)>280){RemoveAnimal(actor.Spawn.Id);continue;}
            if(!managedAttached.Contains(actor.Spawn.Id))AttachManagedLivestock(actor);
            var binding=managedAnimalIndex[actor.Spawn.Id];
            ApplyManagedBody(actor,binding.Lot.BodyMassKg,binding.Lot.Snapshot);actor.Wanted=true;
        }
        animalWanted.RemoveAll(s=>ManagedLivestockId(s.Id)||ManagedWildlifeSuppressed(s.Id));animalManualWanted.RemoveAll(s=>ManagedWildlifeSuppressed(s.Id));
        var evicted=new HashSet<ulong>();
        int budget=ManagedSceneBudget-animals.Values.Count(a=>!a.Dead&&ManagedLivestockId(a.Spawn.Id));
        foreach(var herd in Livestock.Herds.Where(h=>h.Head>0&&HumanDistance(h.Home,Position)<220&&V.Dot(h.Home,frame.Origin)>0).OrderBy(h=>HumanDistance(h.Home,Position)).Take(4))
        {
            int nearby=animals.Values.Count(a=>!a.Dead&&managedAnimalIndex.TryGetValue(a.Spawn.Id,out var b)&&b.Herd==herd);
            foreach(var lot in herd.Stock.ToArray())for(int n=0;n<lot.Count&&nearby<ManagedHerdSceneBudget;n++)
            {
                ulong id=lot.FirstId+(ulong)n*(ulong)lot.IdStep;if(animals.ContainsKey(id)||evicted.Contains(id))continue;
                var source=animalProfiles.FirstOrDefault(p=>p.slug==herd.Species);if(source==null)continue;
                uint hash=Rng.Mix((uint)id^(uint)(id>>32));
                TerrainHandoff.Coordinates(frame,herd.Home,out double hx,out double hz);double angle=(hash%360)*Math.PI/180,radius=1+(hash%19)*.12;
                var at=lot.Snapshot?.Position??ManagedPenTarget(herd,frame.Position(hx+Math.Sin(angle)*radius,hz+Math.Cos(angle)*radius));if(HumanDistance(at,Position)>260)continue;
                var sample=walkingPatch.Sample(at);if(sample.Underwater)continue;
                if(budget<=0)
                {
                    var far=animals.Values.Where(a=>!a.Dead&&ManagedLivestockId(a.Spawn.Id)).OrderByDescending(a=>HumanDistance(a.Planet,Position)).ThenBy(a=>a.Spawn.Id).FirstOrDefault();
                    if(far==null||HumanDistance(far.Planet,Position)<=Math.Max(45,HumanDistance(at,Position)+20))continue;
                    evicted.Add(far.Spawn.Id);RemoveAnimal(far.Spawn.Id);budget++;
                }
                var habitat=sourceWorld.Ecology.Habitat[sample.Cell];
                animalWanted.Add(new FaunaPrototypeSpawn{Id=id,Hash=hash,Profile=ManagedProfile(source,lot.BodyMassKg),Position=at,GroupHome=herd.Home,Taxon=-1,
                    CoatSeed=unchecked((int)hash),Region=sourceWorld.Ecology.Region[sample.Cell],GroundM=sample.ElevationM,WaterM=sample.WaterSurfaceM,
                    ColdC=habitat.ColdTenthsC/10d,Aridity=habitat.AridityMilli/1000d});budget--;nearby++;
            }
        }
    }
    bool UpdateManagedLivestockIntent(Animal animal,float dt)
    {
        EnsureManagedLivestockIndex();if(!managedAnimalIndex.TryGetValue(animal.Spawn.Id,out var binding))return false;
        if(!managedAttached.Contains(animal.Spawn.Id))AttachManagedLivestock(animal);
        animal.NextDecision=animal.Life+1000;animal.HuntTargetId=0;animal.NpcHuntTarget=0;animal.BehaviourAction="managed";
        if(dt<=0||animal.Life<animal.BehaviourAt)return true;animal.BehaviourAt=animal.Life+.6;
        var herd=binding.Herd;TerrainHandoff.Coordinates(frame,herd.Home,out double hx,out double hz);
        double phase=Math.Floor(animal.Life/11)+(animal.Spawn.Hash%101),radius=1.2+(animal.Spawn.Hash%17)*.12;
        V goal=ManagedPenTarget(herd,frame.Position(hx+Math.Sin(phase*2.39996)*radius,hz+Math.Cos(phase*2.39996)*radius));
        if(animal.ThreatUntil>animal.Life)goal=ManagedPenTarget(herd,frame.Position(animal.X+(animal.X-animal.ThreatX)*2,animal.Z+(animal.Z-animal.ThreatZ)*2));
        TerrainHandoff.Coordinates(frame,goal,out double tx,out double tz);double gap=Math.Sqrt(Math.Pow(tx-animal.X,2)+Math.Pow(tz-animal.Z,2));
        animal.TargetHeading=(float)(Math.Atan2(tx-animal.X,tz-animal.Z)*180/Math.PI);
        double care=Math.Max(.15,1-herd.FeedDeficitDays/14*.5-herd.WaterDeficitDays/3*.7);
        animal.TargetSpeed=gap<.5?0:(float)(Math.Min(1.2,animal.Spawn.Profile.walkMps)*care);AnimalRole(animal,animal.TargetSpeed>.05?"walk":"idle");return true;
    }
    void ConstrainManagedLivestockStep(Animal animal,ref double x,ref double z)
    {
        if(!managedAnimalIndex.TryGetValue(animal.Spawn.Id,out var binding)||!ManagedPenClosed(binding.Herd))return;
        bool inside=ManagedPenContains(binding.Herd,animal.Planet),nextInside=ManagedPenContains(binding.Herd,frame.Position(x,z));if(inside==nextInside)return;
        // Refuse an out-of-pen proposed step; never teleport a body through its
        // real fence or replace the existing terrain/water admission afterwards.
        x=animal.X;z=animal.Z;animal.TargetSpeed=0;animal.BehaviourAt=0;
    }
    Animal AimedManagedLivestock(float maximum,out float distance)
    {
        distance=Math.Min(maximum,3.5f);Animal target=null;var ray=new Ray(view.transform.position,view.transform.forward);
        foreach(var animal in animals.Values)
        {
            if(ManagedLivestock.Profile(animal.Spawn.Profile.slug)==null||animal.Dead||animal.Retired||animal.Fade<.5||!animal.Renderer.enabled||!animal.Renderer.bounds.IntersectRay(ray,out float entry)||entry>distance)continue;
            if(!AnimalSurface(animal).Raycast(ray,PosedAnimal(animal),animal.Parts,distance,out float hit,out _,out _,out _))continue;
            if(TraceCombatObstacle(ray,Math.Max(0,hit-.05f),checkGround:false)!=null)continue;target=animal;distance=hit;
        }
        return target;
    }
    bool MayManageHerd(ManagedHerd herd)=>herd.OwnerPerson==PlayerPropertyKey||herd.OwnerPerson==0&&FindManagedPen(herd) is CampObject pen&&PlayerMayUseCamp(pen);
    static bool ManagedFodder(Possession p)=>p!=null&&(p.Kind==PossessionKind.DryGrass||p.Kind==PossessionKind.Straw||p.Kind==PossessionKind.ReedBundle||p.Kind==PossessionKind.GrainHeads||p.Kind==PossessionKind.CleanGrain||p.Kind==PossessionKind.EdibleRoot||p.Kind==PossessionKind.Nuts||p.Kind==PossessionKind.Fruit||p.Kind==PossessionKind.Berries||p.Kind==PossessionKind.PlantMeal);
    static bool ManagedSlaughterTool(Possession p)=>p!=null&&p.UseDamage<1&&(PortableTechnology.Capabilities(p)&(CraftCapability.Cut|CraftCapability.Chop))!=0;
    ManagedHerd CapturePenFor(Animal animal)
    {
        foreach(var pen in Camp.Objects)
        {
            if(pen.CaveSystemId!=0||pen.Blueprint?.Design!=CampDesign.LivestockPen||!PlayerMayUseCamp(pen)||HumanDistance(pen.Position,animal.Planet)>20)continue;
            var herd=Livestock.Herds.FirstOrDefault(h=>h.PenId==pen.Id&&h.Species==animal.Spawn.Profile.slug)??new ManagedHerd{PenId=pen.Id,Species=animal.Spawn.Profile.slug,Home=pen.Position};
            if(FindManagedPen(herd)!=null&&ManagedPenContains(herd,animal.Planet))return herd;
        }
        return null;
    }
    string ManagedLivestockPrompt(float maximum)
    {
        var animal=AimedManagedLivestock(maximum,out _);if(animal==null)return null;EnsureManagedLivestockIndex();
        if(!managedAnimalIndex.TryGetValue(animal.Spawn.Id,out var binding))return Inventory.QuickHeld!=null||CapturePenFor(animal)==null?null:"Enclosed wild animal · Secure as managed stock [E]";
        var held=Inventory.QuickHeld;string action=PaleolithicWater.Vessel(held)&&held.WaterLitres>0?"Water":ManagedFodder(held)?"Feed":ManagedSlaughterTool(held)?"Slaughter":"Inspect stock";
        campPromptRestricted=!MayManageHerd(binding.Herd);return animal.Spawn.Profile.name+" · "+binding.Lot.Sex.ToString().ToLowerInvariant()+" · "+action+" [E] · Breed [Shift+E]";
    }
    bool CaptureEnclosedFounder(Animal animal)
    {
        var herd=CapturePenFor(animal);if(herd==null)return false;
        int active=animals.Values.Count(a=>!a.Dead&&ManagedLivestockId(a.Spawn.Id));
        if(active>=ManagedSceneBudget){InventoryFeedback("There are enough managed animals nearby. Move some stock farther away first.");return true;}
        var pending=animalWanted.Where(s=>ManagedLivestockId(s.Id)&&!animals.ContainsKey(s.Id)).OrderByDescending(s=>HumanDistance(s.Position,Position)).ThenBy(s=>s.Id).ToArray();
        if(active+pending.Length>=ManagedSceneBudget)animalWanted.Remove(pending[0]);
        if(herd.Id!=0&&!MayManageHerd(herd)){InventoryFeedback("This pen's herd belongs to another household.");return true;}
        if(herd.Id==0)
        {
            if(Livestock.Herds.Count>=ManagedLivestock.MaximumHerds){InventoryFeedback("Too many separate herds are being managed.");return true;}
            ulong id=0xb100000000000000UL^animal.Spawn.Id;while(id==0||Livestock.Herds.Any(h=>h.Id==id))id++;
            string penId=herd.PenId;herd=ManagedLivestock.CreateHerd(Livestock,id,herd.Species,herd.Home,LivingClock.CalendarDay,PlayerPropertyKey);herd.PenId=penId;
        }
        herd.Contained=ManagedHerdContained(herd);var profile=ManagedLivestock.Profile(herd.Species);
        var option=animal.Model.Asset.Variations.SelectMany(v=>v.options).FirstOrDefault(o=>o.parts.Length==4&&Enumerable.Range(0,4).All(i=>o.parts[i]==(int)animal.Parts[i]));
        string label=(option?.label??"").ToLowerInvariant();bool female=label.Contains("female")||label.Contains("cow")||label.Contains("doe")||label.Contains("sow");
        bool male=!female&&(label.Contains("male")||label.Contains("bull")||label.Contains("buck")||label.Contains("boar"));
        LivestockSex sex=female?LivestockSex.Female:male?LivestockSex.Male:(animal.Spawn.Hash&1)==0?LivestockSex.Female:LivestockSex.Male;
        bool young=label.Contains("juvenile")||label.Contains("calf")||label.Contains("kid")||label.Contains("piglet");double age=profile.MaturityDays*(young?.25:1.5);
        var snapshot=ManagedAnimalSnapshot(animal,true);
        if(!ManagedLivestock.CaptureFounder(Livestock,herd,snapshot,sex,age,animal.MassKg,true,out string reason)){InventoryFeedback(reason);return true;}
        managedIndexDirty=true;EnsureManagedLivestockIndex();AttachManagedLivestock(animal);managedLivestockAt=0;InventoryFeedback("You secure the animal in the pen.");return true;
    }
    bool TryManagedLivestockInteract(float maximum,bool breed=false)
    {
        var animal=AimedManagedLivestock(maximum,out _);if(animal==null)return false;EnsureManagedLivestockIndex();
        if(!managedAnimalIndex.TryGetValue(animal.Spawn.Id,out var binding))return Inventory.QuickHeld==null&&CaptureEnclosedFounder(animal);
        var herd=binding.Herd;if(!MayManageHerd(herd)){InventoryFeedback("This herd belongs to another household.");return true;}
        var held=Inventory.QuickHeld;string reason;bool supplied=false;
        if(held!=null&&!PlayerMayTake(held)){InventoryFeedback("That item belongs to another household.");return true;}
        if(!breed&&PaleolithicWater.Vessel(held)&&held.WaterLitres>0)
        {supplied=ManagedLivestock.SupplyWater(herd,held,held.WaterLitres,out double litres,out reason);if(supplied)reason="You provide "+litres.ToString("0.##")+" litres of water.";}
        else if(!breed&&ManagedFodder(held))
        {supplied=ManagedLivestock.SupplyFeed(herd,held,Math.Min(5,held.MassKg),out double kg,out reason);if(supplied){if(held.MassKg<=1e-8){RemoveDroppedBody(held.Id);Inventory.Items.Remove(held);}reason="You provide "+kg.ToString("0.##")+" kg of fodder.";}}
        else if(!breed&&ManagedSlaughterTool(held))
        {
            BeginWorldToolWork(held,"Slaughtering the selected managed animal",180,()=>
            {
                if(animal.Retired||animal.Dead||!ManagedLivestockId(animal.Spawn.Id)||!MayManageHerd(herd)||!InventoryReach(transform.InverseTransformPoint(animal.Renderer.bounds.ClosestPoint(view.transform.position)))){InventoryFeedback("The selected animal is no longer within reach.");return;}
                DamageAnimal(animal,animal.Health+1,animal.Renderer.bounds.center,view.transform.forward,0,true);CaptureManagedAnimal(animal,true);InventoryFeedback("Slaughter complete.");
            });return true;
        }
        else if(breed)
        {
            herd.Contained=ManagedHerdContained(herd);bool begun=ManagedLivestock.BeginBreeding(herd,out int females,out reason);
            if(begun){InvalidateManagedLivestock();reason="Breeding begins for "+females+" eligible female(s). Gestation takes "+ManagedLivestock.Profile(herd.Species).GestationDays.ToString("0")+" calendar days of sustained care.";}
        }
        else reason=PortableTechnology.SpeciesName(herd.Species)+" - "+herd.Head+" in this stock. Hold fodder or water to feed; Shift+E to keep a breeding pair together.";
        InventoryFeedback(reason);if(supplied){inventoryNearbyAt=0;RenderInventoryPreview();AnimalRole(animal,AvailableAnimalRole(animal,"eat","idle"));animal.TargetSpeed=0;animal.BehaviourAt=animal.Life+2;}
        return true;
    }
}
