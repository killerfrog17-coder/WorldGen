using System;
using System.Collections.Generic;

namespace WorldGen.Core
{
    public enum ArmourHitZone { Uncovered,Torso,UpperArm,Head }
    public enum ArmourDamageKind { Blunt,Edged,Piercing }
    public readonly struct ArmourImpact
    {
        public readonly double Damage,WoundScale;
        public ArmourImpact(double damage,double woundScale){Damage=damage;WoundScale=woundScale;}
    }
    /// <summary>Coverage and finite condition for the actual worn possessions.
    /// Numerical protection/wear are gameplay priors, not injury predictions.
    /// No padding, full plate harness or armour penetration chemistry is implied.
    /// Forms/coverage: metmuseum.org/essays/the-decoration-of-european-armor
    /// and /essays/arms-and-armor-common-misconceptions-and-frequently-asked-questions.
    /// These sources do not provide quantitative damage coefficients.</summary>
    public static class PortableArmour
    {
        public static ArmourDamageKind DamageKind(Possession weapon)
        {
            var primary=ItemUseRules.Profile(weapon).Primary;
            return primary==ItemPrimaryUse.Edge?ArmourDamageKind.Edged:primary==ItemPrimaryUse.Thrust?ArmourDamageKind.Piercing:ArmourDamageKind.Blunt;
        }
        public static ArmourHitZone BoneZone(string name)
        {
            name=(name??"").ToLowerInvariant();
            if(name=="head"||name.EndsWith(":head"))return ArmourHitZone.Head;
            if(name.Contains("upperarm")||name.Contains("upper_arm"))return ArmourHitZone.UpperArm;
            if(name.Contains("spine")||name.Contains("chest")||name.Contains("rib")||name.Contains("pelvis")||name.Contains("abdomen")||name=="body"||name=="hip")return ArmourHitZone.Torso;
            return ArmourHitZone.Uncovered;
        }
        public static ArmourImpact Apply(IEnumerable<Possession> items,ArmourHitZone zone,ArmourDamageKind kind,double incoming,double penetration=0)
        {
            if(!ItemUseRules.Finite(incoming)||incoming<=0)return new ArmourImpact(0,1);
            Possession armour=null;double best=0;
            if(items!=null)foreach(var item in items)
            {
                if(item==null)continue;
                bool mail=item.Kind==PossessionKind.MailShirt&&item.Place==PossessionPlace.Torso&&(zone==ArmourHitZone.Torso||zone==ArmourHitZone.UpperArm);
                bool helmet=item.Kind==PossessionKind.MetalHelmet&&item.Place==PossessionPlace.Head&&zone==ArmourHitZone.Head;
                if(!mail&&!helmet)continue;
                double condition=ItemUseRules.Clamp(1-item.UseDamage);
                if(condition>best){best=condition;armour=item;}
            }
            if(armour==null)return new ArmourImpact(incoming,1);
            bool solid=armour.Kind==PossessionKind.MetalHelmet;
            double resistance=solid?(kind==ArmourDamageKind.Blunt?.42:kind==ArmourDamageKind.Edged?.82:.62):kind==ArmourDamageKind.Blunt?.12:kind==ArmourDamageKind.Edged?.72:.38;
            resistance*=best*(kind==ArmourDamageKind.Piercing?1-.35*ItemUseRules.Clamp(penetration):1);
            // Very large attacks still hurt through an intact defence. Rings
            // impede an open cut more than they dissipate the underlying blow.
            double stopped=incoming*resistance;
            double woundScale=kind==ArmourDamageKind.Blunt?1:Math.Max(.05,1-resistance*(solid?1.08:1.2));
            armour.UseDamage=ItemUseRules.Clamp(armour.UseDamage+stopped/(Math.Max(.5,armour.MassKg)*900));
            return new ArmourImpact(incoming-stopped,woundScale);
        }
    }
}
