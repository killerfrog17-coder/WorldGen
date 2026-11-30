using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>One pose drives the complete person for both cameras. Actions are
/// layered over locomotion; charge time is supplied by gameplay, never autoplayed.</summary>
sealed class WorldGenSharedHumanMotion : IDisposable
{
    public readonly Dictionary<string,KimodoHumanClip> Clips;
    public readonly AnimationLayerMixerPlayable Output;
    readonly PlayableGraph graph;
    readonly Track locomotion,body,upper,offhand;
    readonly List<AvatarMask> masks=new List<AvatarMask>();
    readonly AvatarMask leftMask,rightMask,upperMask,leftFingerMask,rightFingerMask;
    readonly Transform root,head;
    readonly Vector3 eyeInHead;
    readonly Quaternion headBindRotation;
    readonly bool playerIdle;
    public readonly Vector3 RestEye;
    public Vector3 LocalEye=>root.InverseTransformPoint(head.TransformPoint(eyeInHead));
    double phase,clock,jumpAt;
    float bodyWeight,upperWeight,offWeight;
    readonly float[] appliedLayerWeights={float.NaN,float.NaN,float.NaN,float.NaN};
    bool airborne,maskLeft,maskFingers,upperFingers,upperLeft;
    public string ActionRole {get;private set;}="Empty";
    public double ActionTime {get;private set;}
    public float MoveSpeed {get;private set;}
    public double GaitPhase=>phase;
    public IEnumerable<string> ActionRoles=>body.Index.Keys;
    static readonly HashSet<string> MovementRoles=new HashSet<string>{"Idle","Walk","Run","Sprint","Crouch","CrouchIdle","Jump","Swim","SwimCarry","SwimCarryLeft","SwimCarryTwo","WalkBack","StrafeLeft","StrafeRight","RunBack","RunLeft","RunRight"};

    sealed class Track
    {
        public AnimationMixerPlayable Mixer;
        public AnimationClipPlayable[] Nodes;
        public KimodoHumanClip[] Clips;
        public float[] Weights;
        public float[] AppliedWeights;
        public string Current;
        public Dictionary<string,int> Index;
        public Dictionary<string,KimodoHumanClip> Library;public int Active;public bool Dynamic;
    }
    public WorldGenSharedHumanMotion(PlayableGraph graph,Transform root,KimodoPersonMotion person,bool player,float eyeHeight,Vector3? nativeEyeInHead=null,bool npcActivity=false,KimodoPersonMotion campMotion=null)
    {
        this.graph=graph;
        this.root=root;head=root.GetComponentsInChildren<Transform>(true).First(t=>t.name=="head");
        headBindRotation=Quaternion.Inverse(root.rotation)*head.rotation;
        eyeInHead=nativeEyeInHead??head.InverseTransformPoint(root.TransformPoint(new Vector3(0,eyeHeight,person.EyeForward>.05f?person.EyeForward:.15f)));
        RestEye=LocalEye;playerIdle=player;
        var all=campMotion==null?person.Clips:person.Clips.Concat(campMotion.Clips).ToArray();Clips=all.ToDictionary(c=>c.Role,StringComparer.Ordinal);
        locomotion=MakeTrack(person.Clips.Where(c=>MovementRoles.Contains(c.Role)&&(!npcActivity||c.Role=="Idle"||c.Role=="Walk"||c.Role=="Run"||c.Role=="Sprint"||c.Role=="Crouch"||c.Role=="CrouchIdle"||c.Role=="Jump")).ToArray());
        Output=AnimationLayerMixerPlayable.Create(graph,player?4:npcActivity?3:1);
        graph.Connect(locomotion.Mixer,0,Output,0);Output.SetInputWeight(0,1);
        if(!player)
        {
            if(npcActivity)
            {
                var roles=new HashSet<string>{"Gather","Eat","Drink","WorkCut","WorkDig","WorkKnapping","WorkTwist","ToolGuard","FistsGuard","SleepSide","SitGround","Social","WorkKneeling","Crawl"};
                body=MakeDynamicTrack(all.Where(c=>roles.Contains(c.Role)).ToArray());graph.Connect(body.Mixer,0,Output,1);
                var carry=new HashSet<string>{"SpearReady1","ToolReady","CarryLarge","Eat","Drink","WorkKnapping","WorkCut","WorkTwist"};
                upper=MakeDynamicTrack(all.Where(c=>carry.Contains(c.Role)).ToArray());graph.Connect(upper.Mixer,0,Output,2);
                var npcSpine=root.GetComponentsInChildren<Transform>(true).First(t=>t.name=="spine_01");
                upperMask=MakeMask(root,npcSpine);Output.SetLayerMaskFromAvatarMask(2,upperMask);
            }
            return;
        }
        var actions=person.Clips.Where(c=>!MovementRoles.Contains(c.Role)).ToArray();
        body=MakeTrack(actions);upper=MakeTrack(actions);offhand=MakeTrack(actions);
        graph.Connect(body.Mixer,0,Output,1);graph.Connect(upper.Mixer,0,Output,2);graph.Connect(offhand.Mixer,0,Output,3);
        var spine=root.GetComponentsInChildren<Transform>(true).First(t=>t.name=="spine_01");
        upperMask=MakeMask(root,spine);Output.SetLayerMaskFromAvatarMask(2,upperMask);
        leftMask=MakeMask(root,root.GetComponentsInChildren<Transform>(true).First(t=>t.name=="clavicle_l"));
        rightMask=MakeMask(root,root.GetComponentsInChildren<Transform>(true).First(t=>t.name=="clavicle_r"));
        leftFingerMask=MakeMask(root,root.GetComponentsInChildren<Transform>(true).First(t=>t.name=="hand_l"),true);
        rightFingerMask=MakeMask(root,root.GetComponentsInChildren<Transform>(true).First(t=>t.name=="hand_r"),true);
        Output.SetLayerMaskFromAvatarMask(3,rightMask);
    }
    AvatarMask MakeMask(Transform root,Transform pivot,bool fingersOnly=false)
    {
        var transforms=root.GetComponentsInChildren<Transform>(true);var mask=new AvatarMask();mask.transformCount=transforms.Length;
        for(int i=0;i<transforms.Length;i++)
        {
            string path="";for(var t=transforms[i];t!=root&&t!=null;t=t.parent)path=t.name+(path.Length==0?"":"/"+path);
            mask.SetTransformPath(i,path);mask.SetTransformActive(i,fingersOnly?transforms[i]!=pivot&&transforms[i].IsChildOf(pivot):transforms[i]==pivot||transforms[i].IsChildOf(pivot));
        }
        masks.Add(mask);return mask;
    }
    Track MakeTrack(KimodoHumanClip[] clips)
    {
        var track=new Track{Clips=clips,Nodes=new AnimationClipPlayable[clips.Length],Weights=new float[clips.Length],AppliedWeights=new float[clips.Length],Index=new Dictionary<string,int>()};
        track.Mixer=AnimationMixerPlayable.Create(graph,clips.Length);
        for(int i=0;i<clips.Length;i++)
        {
            track.Nodes[i]=AnimationClipPlayable.Create(graph,clips[i].Clip);track.Nodes[i].SetApplyFootIK(false);track.Nodes[i].SetApplyPlayableIK(false);track.Nodes[i].SetSpeed(0);
            track.Index[clips[i].Role]=i;
            graph.Connect(track.Nodes[i],0,track.Mixer,i);
            track.AppliedWeights[i]=float.NaN;
        }
        return track;
    }
    Track MakeDynamicTrack(KimodoHumanClip[] clips)
    {
        // NPC routines need the current clip and its outgoing blend, not a
        // permanently connected playable for every activity they might do.
        var track=new Track{Dynamic=true,Clips=new KimodoHumanClip[2],Nodes=new AnimationClipPlayable[2],Weights=new float[2],AppliedWeights=new[]{float.NaN,float.NaN},Index=new Dictionary<string,int>(),Library=clips.ToDictionary(c=>c.Role,StringComparer.Ordinal)};
        foreach(var clip in clips)track.Index[clip.Role]=0;track.Mixer=AnimationMixerPlayable.Create(graph,2);return track;
    }
    void PoseDynamic(Track track,string role,double seconds,float dt)
    {
        if(!track.Library.TryGetValue(role,out var clip))return;
        if(track.Current!=role)
        {
            int next=1-track.Active;bool previous=track.Nodes[track.Active].IsValid();
            if(track.Nodes[next].IsValid()){graph.Disconnect(track.Mixer,next);graph.DestroyPlayable(track.Nodes[next]);}
            var node=AnimationClipPlayable.Create(graph,clip.Clip);node.SetApplyFootIK(false);node.SetApplyPlayableIK(false);node.SetSpeed(0);
            track.Nodes[next]=node;track.Clips[next]=clip;graph.Connect(node,0,track.Mixer,next);track.AppliedWeights[next]=float.NaN;track.Weights[next]=previous?0:1;track.Active=next;track.Current=role;
        }
        int active=track.Active,old=1-active;track.Weights[active]=Mathf.MoveTowards(track.Weights[active],1,dt/.12f);track.Weights[old]=1-track.Weights[active];
        track.Nodes[active].SetTime(clip.Loop?Math.Max(0,seconds)%clip.Duration:Math.Max(0,Math.Min(clip.Duration-.00001,seconds)));SetTrackWeight(track,active,track.Weights[active]);SetTrackWeight(track,old,track.Weights[old]);
        if(track.Nodes[old].IsValid())
        {
            if(track.Weights[old]==0){graph.Disconnect(track.Mixer,old);graph.DestroyPlayable(track.Nodes[old]);track.Nodes[old]=default;track.Clips[old]=null;}
            else track.Nodes[old].SetTime(track.Nodes[old].GetTime()+dt);
        }
    }
    public double Duration(string role)=>Clips.TryGetValue(role,out var c)?c.Duration:1;
    static void SetTrackWeight(Track track,int index,float value)
    {
        if(WorldGenPerformance.MemoHumanInputs&&track.AppliedWeights[index]==value)return;
        track.Mixer.SetInputWeight(index,value);track.AppliedWeights[index]=value;
    }
    void SetLayerWeight(int index,float value)
    {
        // Reapplying an identical native weight can dirty the graph even when
        // its pose has not changed. Continue clocks, blending and evaluation;
        // skip only the exact repeated setter, just as for each clip track.
        if(WorldGenPerformance.MemoHumanInputs&&appliedLayerWeights[index]==value)return;
        Output.SetInputWeight(index,value);appliedLayerWeights[index]=value;
    }
    public void Routine(string role,double seconds,float dt)
    {
        if(body==null||playerIdle)return;bool available=role!=null&&body.Index.ContainsKey(role);
        ActionRole=available?role:null;ActionTime=seconds;
        if(available)Pose(body,role,seconds,dt);
        bodyWeight=Mathf.Lerp(bodyWeight,available?1:0,1-Mathf.Exp(-dt*6));SetLayerWeight(1,bodyWeight);
    }
    public void Carry(string role,double seconds,float dt)
    {
        if(upper==null||playerIdle)return;bool available=role!=null&&upper.Index.ContainsKey(role);if(available)Pose(upper,role,seconds,dt);
        upperWeight=Mathf.Lerp(upperWeight,available?1:0,1-Mathf.Exp(-dt*8));SetLayerWeight(2,upperWeight);
    }
    public float LocomotionWeight(string role)
    {
        int index=Array.FindIndex(locomotion.Clips,c=>c.Role==role);
        return index<0?0:locomotion.Mixer.GetInputWeight(index);
    }
    public void AimHead(Quaternion look)=>head.rotation=look*headBindRotation;
    public void Locomotion(float speed,bool inAir,bool crouch,bool swimming,float dt,Vector2 direction=default,string swimRole="Swim")
    {
        MoveSpeed=speed;clock+=dt;
        if(inAir&&!airborne)jumpAt=clock;
        airborne=inAir;
        if(direction.sqrMagnitude<.001f)direction=Vector2.up;else direction.Normalize();
        float sideways=Mathf.Abs(direction.x),back=Mathf.Max(0,-direction.y),forwards=Mathf.Max(0,direction.y),sum=Mathf.Max(.001f,sideways+back+forwards);
        sideways/=sum;back/=sum;forwards/=sum;
        float directionalRun=Mathf.InverseLerp(1.5f,3.4f,speed);
        double stride=crouch?1.1:speed<1.5?1.7:speed<3.4?2.5:3.5;
        string strideRole=crouch?"Crouch":speed<1.5?"Walk":speed<3.4?"Run":"Sprint";
        if(Clips.TryGetValue(strideRole,out var reference)&&reference.TravelMeters>.1)stride=reference.TravelMeters;
        if(!crouch)
        {
            double backStride=Clips.TryGetValue("WalkBack",out var backClip)&&backClip.TravelMeters>.1?backClip.TravelMeters:stride;
            if(Clips.TryGetValue("RunBack",out var backRun)&&backRun.TravelMeters>.1)backStride=backStride*(1-directionalRun)+backRun.TravelMeters*directionalRun;
            string sideRole=direction.x<0?"StrafeLeft":"StrafeRight";
            double sideStride=Clips.TryGetValue(sideRole,out var sideClip)&&sideClip.TravelMeters>.1?sideClip.TravelMeters:stride;
            if(Clips.TryGetValue(direction.x<0?"RunLeft":"RunRight",out var sideRun)&&sideRun.TravelMeters>.1)sideStride=sideStride*(1-directionalRun)+sideRun.TravelMeters*directionalRun;
            stride=forwards*stride+back*backStride+sideways*sideStride;
        }
        if(!inAir&&!swimming)phase=(phase+dt*speed/Math.Max(.3,stride))%1;
        float total=0;
        for(int i=0;i<locomotion.Nodes.Length;i++)
        {
            var c=locomotion.Clips[i];float goal=0;
            if(swimming)goal=c.Role==(Clips.ContainsKey(swimRole)?swimRole:"Swim")?1:0;
            else if(inAir)goal=c.Role=="Jump"?1:0;
            else if(crouch)goal=c.Role==(speed<.08f?"CrouchIdle":"Crouch")?1:0;
            else if(speed<1.5f){float w=Mathf.Clamp01(speed/1.5f);goal=c.Role=="Idle"?1-w:c.Role=="Walk"?w:0;}
            else if(speed<3.4f){float w=Mathf.InverseLerp(1.5f,3.4f,speed);goal=c.Role=="Walk"?1-w:c.Role=="Run"?w:0;}
            else {float w=Mathf.InverseLerp(3.4f,6,speed);goal=c.Role=="Run"?1-w:c.Role=="Sprint"?w:0;}
            if(!swimming&&!inAir&&!crouch)
            {
                if(c.Role=="Walk"||c.Role=="Run"||c.Role=="Sprint")goal*=forwards;
                float moving=Mathf.Clamp01(speed/1.5f);
                if(c.Role=="WalkBack")goal=back*moving*(1-directionalRun);
                if(c.Role=="RunBack")goal=back*moving*directionalRun;
                if(c.Role=="StrafeLeft"&&direction.x<0||c.Role=="StrafeRight"&&direction.x>0)goal=sideways*moving*(1-directionalRun);
                if(c.Role=="RunLeft"&&direction.x<0||c.Role=="RunRight"&&direction.x>0)goal=sideways*moving*directionalRun;
            }
            locomotion.Weights[i]=Mathf.Lerp(locomotion.Weights[i],goal,1-Mathf.Exp(-dt*14));if(locomotion.Weights[i]<.00001f&&goal==0)locomotion.Weights[i]=0;total+=locomotion.Weights[i];
            if(locomotion.Weights[i]==0&&goal==0)continue;
            double time=c.Role=="Jump"?Math.Min(c.Duration-.0001,(clock-jumpAt)/.61*c.Duration):c.Role=="Walk"||c.Role.StartsWith("Run",StringComparison.Ordinal)||c.Role=="Sprint"||c.Role=="Crouch"||c.Role=="WalkBack"||c.Role.StartsWith("Strafe",StringComparison.Ordinal)?phase*c.Duration:clock%c.Duration;
            if(playerIdle&&(c.Role=="Idle"||c.Role=="CrouchIdle"))time=0;
            locomotion.Nodes[i].SetTime(Math.Max(0,time));
        }
        if(total<.001f){int idle=Array.FindIndex(locomotion.Clips,c=>c.Role=="Idle");locomotion.Weights[idle]=total=1;}
        for(int i=0;i<locomotion.Nodes.Length;i++)SetTrackWeight(locomotion,i,locomotion.Weights[i]/total);
    }
    void Pose(Track track,string role,double seconds,float dt)
    {
        if(track.Dynamic){PoseDynamic(track,role,seconds,dt);return;}
        if(!Clips.ContainsKey(role))role="Empty";
        bool initial=track.Current==null;track.Current=role;float total=0;
        for(int i=0;i<track.Nodes.Length;i++)
        {
            float goal=track.Clips[i].Role==role?1:0;
            track.Weights[i]=initial?goal:Mathf.MoveTowards(track.Weights[i],goal,dt/.12f);total+=track.Weights[i];
            if(track.Weights[i]==0&&goal==0)continue;
            var c=track.Clips[i];double time=goal>0?seconds:track.Nodes[i].GetTime()+dt;
            if(playerIdle&&MoveSpeed<.08f&&(c.Role.Contains("Ready")||c.Role=="CarryLarge"||c.Role=="ToolWalk"))time=0;
            track.Nodes[i].SetTime(c.Loop?Math.Max(0,time)%c.Duration:Math.Max(0,Math.Min(c.Duration-.00001,time)));
        }
        for(int i=0;i<track.Nodes.Length;i++)SetTrackWeight(track,i,track.Weights[i]/Math.Max(.0001f,total));
    }
    public void Action(string role,double seconds,bool active,bool fullBody,string other,double otherSeconds,bool otherLeft,float dt,bool fingersOnly=false,bool otherFingersOnly=false,bool primaryLeft=false)
    {
        if(body==null)return;
        ActionRole=role;ActionTime=seconds;
        if(upperFingers!=fingersOnly||upperLeft!=primaryLeft)
        {
            // An arm pose that was masked out during small-item carrying must
            // not briefly appear when switching back to a weapon/action layer.
            upper.Current=null;upperWeight=0;
            upperFingers=fingersOnly;upperLeft=primaryLeft;
            Output.SetLayerMaskFromAvatarMask(2,fingersOnly?(primaryLeft?leftFingerMask:rightFingerMask):upperMask);
        }
        Pose(body,role,seconds,dt);Pose(upper,role,seconds,dt);
        float smoothing=1-Mathf.Exp(-dt*16);
        upperWeight=Mathf.Lerp(upperWeight,active?1:0,smoothing);
        float stationary=1-Mathf.InverseLerp(.05f,.65f,MoveSpeed);
        bodyWeight=Mathf.Lerp(bodyWeight,active&&fullBody&&!airborne?stationary:0,smoothing);
        offWeight=Mathf.Lerp(offWeight,other!=null?1:0,smoothing);
        SetLayerWeight(1,bodyWeight);SetLayerWeight(2,upperWeight);SetLayerWeight(3,offWeight);
        if(other!=null)
        {
            if(maskLeft!=otherLeft||maskFingers!=otherFingersOnly){maskLeft=otherLeft;maskFingers=otherFingersOnly;Output.SetLayerMaskFromAvatarMask(3,otherFingersOnly?(otherLeft?leftFingerMask:rightFingerMask):(otherLeft?leftMask:rightMask));}
            Pose(offhand,other,otherSeconds,dt);
        }
    }
    public void Dispose(){foreach(var mask in masks)UnityEngine.Object.Destroy(mask);}
}
