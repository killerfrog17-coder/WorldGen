using System;
using UnityEngine;
using WorldGen.Core;

public sealed partial class LocalTerrainExplorer
{
    ArmourHitZone HumanArmourZone(CombatHit hit)
    {
        var renderer=hit?.HumanRenderer;var mesh=renderer?.sharedMesh;
        if(mesh==null||hit.Human==null||hit.Triangles==null)return ArmourHitZone.Uncovered;
        int triangle=hit.Face*3;if(triangle<0||triangle+2>=hit.Triangles.Length)return ArmourHitZone.Uncovered;
        var bones=renderer.bones;var weights=mesh.boneWeights;
        float torso=0,arm=0,head=0,total=0;
        for(int k=0;k<3;k++)
        {
            int vertex=hit.Triangles[triangle+k];if(vertex<0||vertex>=weights.Length)return ArmourHitZone.Uncovered;
            var w=weights[vertex];
            void Add(int bone,float weight)
            {
                total+=weight;if(bone<0||bone>=bones.Length||bones[bone]==null)return;
                switch(PortableArmour.BoneZone(bones[bone].name)){case ArmourHitZone.Torso:torso+=weight;break;case ArmourHitZone.UpperArm:arm+=weight;break;case ArmourHitZone.Head:head+=weight;break;}
            }
            Add(w.boneIndex0,w.weight0);Add(w.boneIndex1,w.weight1);Add(w.boneIndex2,w.weight2);Add(w.boneIndex3,w.weight3);
        }
        if(total<=0)return ArmourHitZone.Uncovered;
        if(head>total*.5)
        {
            // Reuse the visible helmet's fitted rim and head pose. The bowl
            // protects above its rim; the open face (and tiny nasal) stays exposed.
            var body=hit.Human.Root.transform;var source=GarmentBody(body);
            if(source==null)return ArmourHitZone.Uncovered;
            var fit=CarryProfile(source,body);Transform skull=null;
            foreach(var bone in source.bones)if(bone!=null&&PortableArmour.BoneZone(bone.name)==ArmourHitZone.Head){skull=bone;break;}
            if(skull==null)return ArmourHitZone.Uncovered;
            float height=source.transform.TransformVector(fit.Up*fit.Height).magnitude;
            var turn=skull.rotation*Quaternion.Inverse(source.transform.rotation*fit.HeadBind);
            var rim=skull.position+turn*body.up*(height*.045f);
            return Vector3.Dot(hit.Point-rim,turn*body.up)>=0?ArmourHitZone.Head:ArmourHitZone.Uncovered;
        }
        if(torso>total*.5)return ArmourHitZone.Torso;
        if(arm>total*.5)return ArmourHitZone.UpperArm;
        return ArmourHitZone.Uncovered;
    }
    ArmourImpact ProtectHuman(HumanActor actor,CombatHit hit,double damage,ArmourDamageKind kind,double penetration)
        =>PortableArmour.Apply((actor==humanPlayer?Inventory:actor.Belongings)?.Items,HumanArmourZone(hit),kind,damage,penetration);
}
