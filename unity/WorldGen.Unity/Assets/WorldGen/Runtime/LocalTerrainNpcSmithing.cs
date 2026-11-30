using System;
using System.Linq;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    CampObject NpcSmithHearth(HumanActor actor)=>Camp.Objects.FirstOrDefault(c=>c.NpcGroup==actor.GroupId&&c.NpcHousehold==actor.Resident.Household&&c.Id.EndsWith("-smithy-hearth",StringComparison.Ordinal));
    V NpcSmithWorkPoint(CampObject fire)
    {
        TerrainHandoff.Coordinates(frame,fire.Position,out double x,out double z);double heading=fire.Heading*Math.PI/180;
        // The actual hearth owns its working side. A broad itinerary's sampled
        // destination must not put the worker behind a fitted canopy post.
        return frame.Position(x+Math.Sin(heading)*1.1,z+Math.Cos(heading)*1.1);
    }
    bool NpcSmithTools(HumanActor actor)
    {
        if(actor.Belongings==null)return false;
        var hammer=actor.Belongings.AtHand(PossessionPlace.RightHand);var tongs=actor.Belongings.AtHand(PossessionPlace.LeftHand);
        return hammer!=null&&tongs!=null&&ItemUseRules.Condition(hammer)>0&&ItemUseRules.Condition(tongs)>0&&
            (hammer.Kind==PossessionKind.IronHammer&&tongs.Kind==PossessionKind.IronTongs||tongs.Kind==PossessionKind.IronHammer&&hammer.Kind==PossessionKind.IronTongs);
    }
    HumanActor NpcSmithAt(CampObject fire)
    {
        foreach(var actor in livingPeople.Values)
            if(actor.Health>0&&actor.GroupId==fire.NpcGroup&&actor.CurrentActivity==HumanActivity.Craft&&actor.Routine?.Role=="Smithing"&&
               !actor.TaskWaiting&&!actor.FetchingGear&&actor.Threat==null&&actor.MaterialTask?.Purpose=="smithing"&&actor.MaterialTask.WorkFire==fire&&
               actor.MaterialTask.ClaimUntil>=UnityEngine.Time.unscaledTimeAsDouble&&actor.Speed<.2&&HumanDistance(actor.Planet,actor.MaterialTask.WorkPoint)<=.5&&HumanDistance(actor.Planet,fire.Position)<1.65&&NpcSmithTools(actor))return actor;
        return null;
    }
    void WorkNpcSmithy(HumanActor actor,LivingGroup group,float dt,V target)
    {
        var fire=NpcSmithHearth(actor);
        if(fire?.Copper?.Lined!=true){actor.TaskWaiting=true;actor.TaskDetail="waiting for the actual household forge to be ready";return;}
        var bellows=fire.Copper.Gear.FirstOrDefault(p=>p.Kind==PossessionKind.LeatherBellows&&ItemUseRules.Condition(p)>0);
        if(bellows==null||!CopperCrafting.NozzleReady(CopperGear(fire,PossessionKind.FiredTuyere)))
        {actor.TaskWaiting=true;actor.TaskDetail="needs usable bellows and a fired air nozzle";return;}
        if(HumanDistance(actor.Planet,target)>.5||actor.Speed>=.2)
        {actor.TaskDetail="walking to the forge working side";return;}
        if(copperCareCamp==fire&&copperCareWork!=null){actor.TaskWaiting=true;actor.TaskDetail="letting the other worker use the forge";return;}
        // Settle elapsed heat before acquiring work, so arriving at an idle
        // forge never awards the unobserved interval as productive labour.
        AdvanceCopperWorkshop(fire);
        var task=actor.MaterialTask??(actor.MaterialTask=new NpcMaterialTask());
        if(task.Purpose!="smithing"){task.Purpose="smithing";task.Work=0;}
        task.WorkFire=fire;task.WorkPoint=target;task.ClaimUntil=UnityEngine.Time.unscaledTimeAsDouble+.5;
        TerrainHandoff.Coordinates(frame,fire.Position,out double fireX,out double fireZ);actor.TargetYaw=(float)(Math.Atan2(fireX-actor.Motor.X,fireZ-actor.Motor.Z)*180/Math.PI);
        var hearth=fire.Copper;
        if(LaterMetallurgy.ForgeReason(hearth,PossessionKind.IronNails).Length>0||hearth.CharcoalKg<=.00001)
        {actor.TaskWaiting=true;actor.TaskDetail="the finite forge charge is exhausted; needs iron stock and charcoal";return;}
        if(!hearth.Burning)
        {
            if(!fire.Burning&&fire.EmberSeconds<=0)
            {
                var right=actor.Belongings.AtHand(PossessionPlace.RightHand);var left=actor.Belongings.AtHand(PossessionPlace.LeftHand);
                var kit=right?.Kind==PossessionKind.HandDrillSet?right:left?.Kind==PossessionKind.HandDrillSet?left:null;
                if(kit==null||ItemUseRules.Condition(kit)<=0||CampRules.IgniteReason(fire,true).Length>0)
                {actor.TaskWaiting=true;actor.TaskDetail="needs the actual held fire kit, tinder and kindling to light the forge";return;}
                task.Work+=NpcWorkSeconds(dt);actor.TaskDetail="lighting the forge kindling with the fire drill";
                if(task.Work<150)return;
                CampRules.Ignite(fire,true);InvalidateCampVisual(fire);
            }
            if(!CopperWorking.Ignite(hearth,fire.Burning||fire.EmberSeconds>0))return;
            task.Work=0;actor.GearAt=0;NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.LitFire,fire.Id,"the household forge",PlayerRules.SolarDays);
            actor.TaskDetail="the forge is lit; preparing the actual hammer and tongs";return;
        }
        if(!NpcSmithTools(actor)){actor.TaskWaiting=true;actor.TaskDetail="needs the actual usable hammer and tongs for hot work";return;}
        LaterMetallurgy.BeginForge(hearth,PossessionKind.IronNails);hearth.AirRate=.9;
        hearth.AirUntilCampSeconds=Camp.SimulatedSeconds+NpcWorkSeconds(dt)*1.5+.5;
        var product=LaterMetallurgy.TakeForge(hearth,target);
        if(product==null){actor.TaskDetail=hearth.TemperatureC<700?"working the bellows to heat the actual iron charge":"forging nails from the actual hot iron charge";return;}
        NpcOwnership.Assign(product,actor.Resident,actor.GroupId);product.Place=PossessionPlace.Ground;product.Position=target;actor.Belongings.Items.Add(product);
        // Hot work is set down to cool, never packed red-hot into clothing.
        PublishNpcGroundGoods(actor);inventoryNearbyAt=0;
        NpcMemoryFor(actor.ResidentId).Did(NpcDeedKind.Made,product.Id,product.Name,PlayerRules.SolarDays);actor.TaskDetail="set the forged nails aside to cool";
    }
}
