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
    public IEnumerator CheckArmourFlow(string output,List<string> report)
    {
        void Check(bool ok,string text){if(!ok)throw new InvalidOperationException("ARMOUR "+text);report.Add("PASS "+text);Debug.Log("ARMOUR PASS "+text);}
        bool ZoneTriangle(int[] triangles,int face,BoneWeight[] weights,Transform[] bones,ArmourHitZone zone)
        {
            float matched=0,total=0;
            void Add(int bone,float weight){total+=weight;if(bone>=0&&bone<bones.Length&&bones[bone]!=null&&PortableArmour.BoneZone(bones[bone].name)==zone)matched+=weight;}
            for(int i=0;i<3;i++){int vertex=triangles[face*3+i];if(vertex<0||vertex>=weights.Length)return false;var w=weights[vertex];Add(w.boneIndex0,w.weight0);Add(w.boneIndex1,w.weight1);Add(w.boneIndex2,w.weight2);Add(w.boneIndex3,w.weight3);}
            return total>0&&matched>total*.5;
        }
        CombatHit Contact(HumanActor subject,ArmourHitZone zone,bool exposedHead=false)
        {
            foreach(var skin in subject.Root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if(skin.name.StartsWith("hair ",StringComparison.Ordinal)||skin.sharedMesh==null)continue;
                var posed=PosedHuman(skin);var weights=skin.sharedMesh.boneWeights;var bones=skin.bones;
                for(int face=0;face<posed.Triangles.Length/3;face++)
                {
                    // Snapshot the skin weights once, rather than copying the
                    // native mesh arrays through every rejected test triangle.
                    if(!ZoneTriangle(posed.Triangles,face,weights,bones,exposedHead?ArmourHitZone.Head:zone))continue;
                    int a=posed.Triangles[face*3],b=posed.Triangles[face*3+1],c=posed.Triangles[face*3+2];
                    var candidate=new CombatHit{Human=subject,HumanRenderer=skin,Face=face,Point=(posed.Vertices[a]+posed.Vertices[b]+posed.Vertices[c])/3,Normal=Vector3.back,Vertices=posed.Vertices,Uvs=posed.Uvs,Uv=(posed.Uvs[a]+posed.Uvs[b]+posed.Uvs[c])/3,Triangles=posed.Triangles};
                    if(HumanArmourZone(candidate)==zone)return candidate;
                }
            }
            return null;
        }
        Directory.CreateDirectory(output);double deadline=Time.unscaledTimeAsDouble+90;
        while(!InitialViewReady&&Time.unscaledTimeAsDouble<deadline)yield return null;
        Check(InitialViewReady&&CenterReady&&humanPlayer!=null,"Normal terrain and player are ready for focused armour contacts");
        InitializeInventory();CapturePlayerBlood();var oldInventory=Inventory;var oldVitals=Vitals;var oldMode=Mode;bool oldPaused=paused,oldGuard=combatGuarding,oldOpen=inventoryOpen,oldFlying=motion.Flying;
        HumanActor npc=null;
        try
        {
            paused=true;combatGuarding=false;SetInventoryOpen(false);
            ClearHumanBlood(humanPlayer);PlayerRules.Inventory=new PlayerInventory{PlayerName=oldInventory.PlayerName};PlayerRules.Survival=new PlayerSurvival();PlayerRules.Mode=GameMode.Survival;Vitals.Restore();ApplyPlayerMode();
            double searchX=motion.X,searchZ=motion.Z,siteDeadline=Time.unscaledTimeAsDouble+90;bool drySite=false;int wetSites=0,steepSites=0;
            for(int site=0;site<56&&!drySite&&Time.unscaledTimeAsDouble<siteDeadline;site++)
            {
                double angle=site*2.399963229728653,radius=4+Math.Sqrt(site)*39.8,x=searchX+Math.Sin(angle)*radius,z=searchZ+Math.Cos(angle)*radius;
                bool wet=false,steep=false;
                // Ordinary Ground refreshes the indexed walking patch before
                // samples. Check the observer and the ordinary 7–17m spawn
                // neighbourhood, without inventing terrain or a human floor.
                for(int probe=0;probe<9&&!wet&&!steep;probe++)
                {
                    double a=(probe-1)*Math.PI/4,px=x+(probe==0?0:Math.Sin(a)*18),pz=z+(probe==0?0:Math.Cos(a)*18);
                    double floor=Ground(px,pz);var sample=walkingPatch.Sample(frame.Position(px,pz));wet=sample.Underwater;
                    if(!wet)steep=Math.Abs(Ground(px+1,pz)-floor)>.35||Math.Abs(Ground(px,pz+1)-floor)>.35;
                }
                if(wet){wetSites++;continue;}if(steep){steepSites++;continue;}
                double siteFloor=Ground(x,z);motion.Place(x,z,siteFloor);paused=false;UpdateCamera();yield return null;
                double readyUntil=Math.Min(siteDeadline,Time.unscaledTimeAsDouble+45);
                while((!CenterReady||!double.IsFinite(VisibleGround(x,z,double.NaN,out int level))||level>0)&&Time.unscaledTimeAsDouble<readyUntil)yield return null;
                paused=true;Ground(x,z);
                if(!CenterReady||!double.IsFinite(VisibleGround(x,z,double.NaN,out int readyLevel))||readyLevel>0||walkingPatch.Sample(frame.Position(x,z)).Underwater)continue;
                motion.Place(x,z,Ground(x,z));PreparePlayerSolids();UpdateCamera();drySite=true;
            }
            File.WriteAllText(Path.Combine(output,"armour-site.txt"),"dry="+drySite+" wetSites="+wetSites+" steepSites="+steepSites+" relative="+(motion.X-searchX)+","+(motion.Z-searchZ));
            Check(drySite,"A bounded ordinary terrain search finds a dry, rendered spawn neighbourhood within300m");
            Check(SpawnHumans(1)==1,"One ordinary native human is spawned on the current dry walking patch");npc=humanNpcs.Last();npc.Belongings=new PlayerInventory();
            report.Add("FIXTURE catalogue mail, open helmet and sword stocks are supplied to test combat, without animals or the metallurgy bootstrap. Resistance coefficients are gameplay priors.");
            Possession Stock(PlayerInventory stock,PossessionKind kind,PossessionPlace place){var p=PortableTechnology.Create(kind,Position);p.Place=place;stock.Items.Add(p);return p;}
            var mail=Stock(npc.Belongings,PossessionKind.MailShirt,PossessionPlace.Torso);var helmet=Stock(npc.Belongings,PossessionKind.MetalHelmet,PossessionPlace.Head);var sword=PortableTechnology.Create(PossessionKind.IronSword,Position);UpdateNpcProps(npc,null,"");
            var torso=Contact(npc,ArmourHitZone.Torso);var crown=Contact(npc,ArmourHitZone.Head);var face=Contact(npc,ArmourHitZone.Uncovered,true);
            Check(torso!=null&&crown!=null&&face!=null,"Actual posed native triangles distinguish torso, protected crown and exposed lower head");
            DamageHuman(npc,20,torso,Vector3.forward,weapon:sword);double protectedDamage=100-npc.Health,protectedBleed=npc.Bleeding?.Rate??0;
            Check(protectedDamage>0&&protectedDamage<20&&mail.UseDamage>0&&npc.Bleeding!=null,"NPC mail reduces real contact health loss and wears the actual shirt");
            double savedWear=mail.UseDamage;var restored=WorldJson.Read<PlayerInventory>(WorldJson.Write(npc.Belongings));restored.Validate();
            Check(restored.Items.First(p=>p.Id==mail.Id).UseDamage==savedWear,"Real contact wear survives current inventory serialization");
            mail.Place=PossessionPlace.Ground;npc.Health=100;npc.Bleeding=null;DamageHuman(npc,20,torso,Vector3.forward,weapon:sword);
            Check(Math.Abs(npc.Health-80)<1e-8&&(npc.Bleeding?.Rate??0)>protectedBleed&&mail.UseDamage==savedWear,"Removing NPC mail restores full health loss and a worse open wound without wearing packed armour");
            npc.Health=100;npc.Bleeding=null;DamageHuman(npc,20,crown,Vector3.forward,weapon:sword);double helmetWear=helmet.UseDamage;
            Check(npc.Health>80&&npc.Health<100&&helmetWear>0,"Worn helmet reduces actual crown damage and acquires wear");
            npc.Health=100;npc.Bleeding=null;DamageHuman(npc,20,face,Vector3.forward,weapon:sword);
            Check(Math.Abs(npc.Health-80)<1e-8&&helmet.UseDamage==helmetWear,"The same open helmet leaves a lower-face contact exposed");
            mail.Place=PossessionPlace.Torso;mail.UseDamage=1;npc.Health=100;npc.Bleeding=null;DamageHuman(npc,20,torso,Vector3.forward,weapon:sword);
            Check(Math.Abs(npc.Health-80)<1e-8,"Broken worn mail cannot provide residual immunity");
            var playerMail=Stock(Inventory,PossessionKind.MailShirt,PossessionPlace.Torso);var playerHelmet=Stock(Inventory,PossessionKind.MetalHelmet,PossessionPlace.Head);UpdateInventoryVisuals();
            var playerTorso=Contact(humanPlayer,ArmourHitZone.Torso);var playerCrown=Contact(humanPlayer,ArmourHitZone.Head);Check(playerTorso!=null&&playerCrown!=null,"Player fitted surfaces expose their own torso and crown contacts");
            DamageHuman(humanPlayer,20,playerTorso,Vector3.forward,weapon:sword);
            Check(Vitals.Health<100&&Vitals.Health>80&&playerMail.UseDamage>0&&Vitals.Bleeding!=null,"Player mail protects actual survival health and bleeding through the same path as NPC mail");
            Vitals.Restore();DamageHuman(humanPlayer,20,playerCrown,Vector3.forward,weapon:sword);
            Check(Vitals.Health<100&&Vitals.Health>80&&playerHelmet.UseDamage>0,"Player helmet protects a real crown contact and wears its owned stock");
            File.WriteAllText(Path.Combine(output,"armour-contact.txt"),"NPC protected torso health loss="+protectedDamage+" /20; bleed rate="+protectedBleed+"; mail wear="+savedWear+"; helmet wear="+helmetWear+"\nNative points: torso="+torso.Point+" crown="+crown.Point+" exposed lower head="+face.Point);
        }
        finally
        {
            if(npc!=null){humanNpcs.Remove(npc);DestroyHuman(npc);}
            ClearHumanBlood(humanPlayer);PlayerRules.Inventory=oldInventory;PlayerRules.Survival=oldVitals;PlayerRules.Mode=oldMode;combatGuarding=oldGuard;paused=oldPaused;ApplyPlayerMode();motion.Flying=oldFlying;RestorePlayerBlood();UpdateInventoryVisuals();SetInventoryOpen(oldOpen);
        }
    }
}
