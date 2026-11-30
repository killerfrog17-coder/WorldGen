using System;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    void DamageHuman(HumanActor actor,double damage,CombatHit hit,Vector3 direction,double momentum=0,long aggressor=0,ulong animal=0,bool woundOnly=false,Possession weapon=null,bool animalWound=false)
    {
        if(actor==null||damage<=0||!ItemUseRules.Finite(damage))return;
        if(actor!=humanPlayer&&actor.Health<=0)return;
        if(actor==humanPlayer)damage=GuardedPlayerDamage(damage,actor.Root.transform.position-direction*3);
        if(!woundOnly&&hit!=null&&(actor!=humanPlayer||SurvivalActive))
        {
            var protection=ProtectHuman(actor,hit,damage,animalWound?ArmourDamageKind.Piercing:PortableArmour.DamageKind(weapon),animalWound?.55:ItemUseRules.EffectivePenetration(weapon));
            damage=protection.Damage;
            if(animalWound)
            {
                var wound=actor==humanPlayer?(Vitals.Bleeding??=new BleedingState()):(actor.Bleeding??=new BleedingState());
                BleedingRules.Wound(wound,damage*protection.WoundScale/100,.55*protection.WoundScale,1,(.025+Math.Min(.1,momentum*.002))*protection.WoundScale,TorsoContact(hit));wound.LastUpdatedDays=PlayerRules.SolarDays;
            }
            else RegisterCombatWound(hit,weapon,damage,direction,protection.WoundScale);
        }
        if(actor==humanPlayer)
        {
            double before=Vitals.Health;PlayerDamageRules.Apply(Vitals,Mode,damage,PlayerDeathCause.Combat);
            if(Vitals.Health<before){PlayItemEffect("body-hit",hit?.Point??actor.Root.transform.position,.6f,true);PaintHumanBlood(actor,hit,before-Vitals.Health);PauseItemCraft(ActiveItemCraft);CancelWorldToolWork();CapturePlayerBlood();}
            return;
        }
        if(!woundOnly)WitnessNpcAssault(actor,aggressor==0&&animal==0?PlayerPropertyKey:aggressor,animal);
        actor.Health=Math.Max(0,actor.Health-damage);PaintHumanBlood(actor,hit,damage);
        PlayItemEffect("body-hit",hit?.Point??actor.Root.transform.position,.6f);
        if(actor.Health<=0)
        {
            DropNpcPossessions(actor);
            ClearNpcProps(actor);
            CaptureLivingPerson(actor);
            DestroyInventoryVisual(actor.InfantCarrier);actor.InfantCarrier=null;
            actor.Graph.Stop();actor.Animator.enabled=false;actor.Ragdoll=gameObject.AddComponent<WorldGenHumanRagdoll>();
            var movement=new Vector3(Mathf.Sin(actor.Yaw*Mathf.Deg2Rad),0,Mathf.Cos(actor.Yaw*Mathf.Deg2Rad))*actor.Speed;
            actor.Ragdoll.Begin(actor.Root,(x,z)=>(float)(actor.ResidentId==0?Ground(x+originX,z+originZ):VisibleGround(x+originX,z+originZ,actor.Motor.Y-TerrainMotion.EyeHeightM)),movement+direction*(float)Math.Min(4,momentum/70));
            foreach(var renderer in actor.Root.GetComponentsInChildren<SkinnedMeshRenderer>())renderer.updateWhenOffscreen=true;
        }
        else if(actor.Resident==null)
        {actor.TargetYaw=(float)(Math.Atan2(actor.Motor.X-motion.X,actor.Motor.Z-motion.Z)*180/Math.PI);actor.TargetSpeed=6;actor.Decision=Time.unscaledTime+8;}
    }
}
