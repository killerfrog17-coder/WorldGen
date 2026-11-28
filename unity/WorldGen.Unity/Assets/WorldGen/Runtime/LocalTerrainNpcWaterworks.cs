using System;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    double npcWaterworksAt;
    static string NpcWeirId(LivingGroup group)=>"npc-"+group.Situation.Band.Id.ToString("x")+"-"+group.Situation.Camp.Id.ToString("x")+"-fish-weir";
    void ConfigureNpcWaterworks(LivingGroup group,bool unvisited,bool initialStock)
    {
        long site=group.Situation.Camp.Id;
        var existing=Camp.Objects.FirstOrDefault(c=>c.Id==NpcWeirId(group));
        string opportunity=NpcWeirId(group)+"-planned";
        var recorded=Inventory.ToolResources.FirstOrDefault(r=>r.Id==opportunity);
        if(existing!=null&&recorded==null){recorded=ToolResource(opportunity);recorded.Harvests=1;}
        if(group.WeirSite==site)
        {group.FishWeir=existing;if(!unvisited){group.InheritedWeir=false;group.MayPlanWeir=existing==null&&(recorded?.Harvests??0)==0;}return;}
        group.WeirSite=site;group.WeirProbe=0;group.WeirSurveyAt=0;
        group.FishWeir=existing;
        // The ordinary local tool ledger remembers that a weir was actually
        // proposed, including after removal. A camp that learns the technique
        // after its first visit can still construct its first real weir.
        group.MayPlanWeir=group.FishWeir==null&&(recorded?.Harvests??0)==0;
        group.InheritedWeir=unvisited&&initialStock&&group.BandHas(ForagerDevelopment.FishWeirs)&&group.Situation.Phase==HumanCampPhase.Occupied;
    }
    void UpdateNpcWaterworks()
    {
        double now=Time.unscaledTimeAsDouble;if(now<npcWaterworksAt)return;npcWaterworksAt=now+.5;
        foreach(var group in livingOrdered)
        {
            if(!group.CampLoaded||group.TraceOnly||group.Residents==null||!group.Grounded||!group.MayPlanWeir||group.WeirSurveyAt>now||group.Resources?.HasWater!=true)continue;
            if(!group.Situation.Camp.LongStay||!group.BandHas(ForagerDevelopment.FishWeirs)||group.Situation.Phase!=HumanCampPhase.Occupied&&group.Situation.Phase!=HumanCampPhase.SettingUp)continue;
            if(HumanDistance(group.Resources.Water,Position)>350)continue;
            group.WeirSurveyAt=now+2;
            TerrainHandoff.Coordinates(frame,group.Resources.Water,out double bx,out double bz);
            for(int probe=0;probe<3&&group.WeirProbe<64;probe++)
            {
                int ordinal=group.WeirProbe++;double angle=ordinal*2.399963229728653+HumanHash(group.Situation.Camp.Id)%628*.01,reach=.55*Math.Sqrt(ordinal);
                double x=bx+Math.Sin(angle)*reach,z=bz+Math.Cos(angle)*reach;var at=frame.Position(x,z);var sample=walkingPatch.Sample(at);
                if(!MesolithicWaterworks.WeirWater(sample.WaterKind,SampleMotionWater(x,z).Surface-CampFloor(x,z)))continue;
                var plan=CampBlueprints.Create(CampDesign.FishWeir,2,1.5,CampCover.Reed,layoutSeed:unchecked((int)group.Situation.Camp.Id));
                double yaw=Math.Atan2(x-bx,z-bz)*180/Math.PI;
                if(!WaterworksSite(plan,new Vector3((float)(x-originX),(float)CampFloor(x,z),(float)(z-originZ)),(float)yaw,out _))continue;
                bool access=true;double previous=CampFloor(bx,bz);
                for(int i=1;i<=8&&access;i++)
                {
                    double px=bx+(x-bx)*i/8,pz=bz+(z-bz)*i/8;var s=walkingPatch.Sample(frame.Position(px,pz));double floor=CampFloor(px,pz),depth=SampleMotionWater(px,pz).Surface-floor;
                    access=Math.Abs(floor-previous)<=.45&&(!s.Underwater||MesolithicWaterworks.WeirWater(s.WaterKind,depth));previous=floor;
                }
                if(!access)continue;
                var weir=new CampObject{Id=NpcWeirId(group),Kind=CampKind.Blueprint,NpcGroup=group.Situation.Band.Id,NpcSite=group.Situation.Camp.Id,Blueprint=plan,Position=at,Heading=yaw,LastSimulatedSeconds=Camp.SimulatedSeconds,WeatheredThroughCalendarDay=LivingClock.CalendarDay};
                if(group.InheritedWeir)HumanCampLayout.FitShelter(weir,plan.FloorHeights);
                Camp.Objects.Add(weir);ToolResource(weir.Id+"-planned").Harvests=1;group.FishWeir=weir;group.MayPlanWeir=false;group.NeedsCampWork|=!CampBlueprints.Complete(plan);campUpdateAt=0;StoreLivingCamp(group);break;
            }
            if(group.WeirProbe>=64)group.MayPlanWeir=false;
            return; // One bounded survey slice across all loaded communities.
        }
    }
    bool NpcWeirWadeAllowed(HumanActor actor,V point)
    {
        if(actor.Resident.AgeYears<14||!livingGroups.TryGetValue(actor.GroupId,out var group))return false;
        var weir=group.FishWeir;
        bool collecting=actor.MaterialTask?.FishingWeir==weir&&actor.MaterialTask?.Purpose=="weir-catch";
        bool building=(actor.CurrentActivity==HumanActivity.BuildCamp||actor.CurrentActivity==HumanActivity.PackCamp)&&actor.CampTask?.Object==weir?.Id;
        if(weir==null||!collecting&&!building||HumanDistance(weir.Position,point)>5||!Camp.Objects.Contains(weir))return false;
        var sample=walkingPatch.Sample(point);if(!sample.Underwater)return true;
        TerrainHandoff.Coordinates(frame,point,out double x,out double z);
        return MesolithicWaterworks.WeirWater(sample.WaterKind,SampleMotionWater(x,z).Surface-CampFloor(x,z));
    }
    bool TryNpcWeirCatch(HumanActor actor,LivingGroup group,float dt,ref V target)
    {
        var task=actor.MaterialTask;var weir=group.FishWeir;
        if(actor.Resident.AgeYears<14||weir==null||!Camp.Objects.Contains(weir)||!weirFish.TryGetValue(weir.Id,out var fish)||fish.Dead||fish.Root==null||NpcMaterialClaimed(actor,0,weir.Id))return false;
        if(task.FishingWeir!=weir)
        {
            if(actor.SimulationAge<task.SearchAt)return false;
            task.FishingWeir=weir;task.Purpose="weir-catch";task.Work=0;task.Loose=null;task.Natural=task.Grass=task.BindingCraft=false;task.WildPatch=null;task.PlantPropagule=null;
        }
        task.ClaimUntil=Time.unscaledTimeAsDouble+3;target=fish.FishingAnchor;actor.TaskWaiting=false;actor.TaskDetail="checking the community's fish-weir pocket";
        if(HumanDistance(actor.Planet,target)>1.8)return true;
        task.Work+=NpcWorkSeconds(dt);if(task.Work<60)return true;
        if(TakeWeirFish(weir,actor.Planet,out var caught))
        {
            var record=ToolResource("loot-"+caught.Spawn.Id.ToString("x16"));
            if(record.Harvests==0)
            {
                record.Harvests=1;
                foreach(var item in Foraging.AnimalLoot(caught.Spawn.Id,caught.Spawn.Profile.slug,"water",caught.MassKg,actor.Planet,caught.Coat,unchecked((int)caught.Spawn.Hash),false,false,false))
                {item.CorpseOwner=0;item.Place=PossessionPlace.Ground;NpcCarryProduced(actor,item);}
                RememberAnimal(caught,true);
            }
            NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Gathered,weir.Id,"the actual fish held in the weir",PlayerRules.SolarDays);task.Delivering=actor.Belongings.Items.Where(p=>actor.Belongings.Carried(p)&&Foraging.Food(p)).Sum(p=>p.MassKg)>=.4;
        }
        task.FishingWeir=null;task.ClaimUntil=0;task.Work=0;task.SearchAt=actor.SimulationAge+4;return true;
    }
    bool StartNpcBindingCraft(HumanActor actor,NpcMaterialTask task)
    {
        if(!livingGroups.TryGetValue(actor.GroupId,out var group)||!group.BandHas(7))return false;
        var stock=actor.Belongings;
        var job=stock.Crafts.FirstOrDefault(j=>j.RecipeId=="prepare-fibres"||j.RecipeId=="twist-cord");
        if(job==null)
        {
            var raw=stock.Items.FirstOrDefault(p=>stock.Carried(p)&&p.Kind==PossessionKind.PreparedFibre)??stock.Items.FirstOrDefault(p=>stock.Carried(p)&&p.Kind==PossessionKind.RawFibre);
            if(raw==null)return false;var recipe=PortableCrafting.Recipe(raw.Kind==PossessionKind.RawFibre?"prepare-fibres":"twist-cord");
            if(!PortableCrafting.Plan(stock,stock.Items.Where(stock.Carried),recipe,raw.Id,out var plan,out _))return false;job=PortableCrafting.Start(stock,plan);
        }
        job.Running=true;task.BindingCraft=true;return true;
    }
    void AdvanceNpcBindingCraft(HumanActor actor,NpcMaterialTask task,float dt,ref V target)
    {
        target=actor.Planet;actor.TaskWaiting=false;actor.TaskDetail="preparing actual plant fibres for construction lashings";
        var stock=actor.Belongings;var job=stock.Crafts.FirstOrDefault(j=>j.Running&&(j.RecipeId=="prepare-fibres"||j.RecipeId=="twist-cord"));
        if(job==null){task.BindingCraft=false;task.SearchAt=0;return;}
        var made=StoneCrafting.Advance(stock,job,dt,PlayerRules.Settings);
        if(made==null)return;
        NpcOwnership.Assign(made,actor.Resident,actor.GroupId);NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Made,made.Id,made.Name+" for construction",PlayerRules.SolarDays);
        if(made.Place==PossessionPlace.Ground){stock.Items.Remove(made);NpcCarryProduced(actor,made,NpcDeedKind.Made);}else PublishNpcGroundGoods(actor);
        task.BindingCraft=false;task.SearchAt=0;
    }
}
