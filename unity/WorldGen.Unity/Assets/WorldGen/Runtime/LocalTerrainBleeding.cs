using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    readonly Dictionary<ulong,double> bloodDropAt=new Dictionary<ulong,double>();
    double remoteBleedingAt,bloodMeshAt,bloodMeshOriginX,bloodMeshOriginZ,bloodMeshExpiryAt;bool bloodMeshDirty;V bloodMeshObserver;int bloodGroundRevision;
    LocalTerrainFrame bloodMeshFrame;GameObject bloodTraceRoot;Mesh bloodTraceMesh;Material bloodTraceMaterial;
    readonly Dictionary<string,bool[]> bleedingTorsoBones=new Dictionary<string,bool[]>();
    static bool TorsoBone(string name)
    {name=(name??"").ToLowerInvariant();return name.Contains("spine")||name.Contains("chest")||name.Contains("rib")||name.Contains("pelvis")||name.Contains("abdomen")||name=="body"||name=="hip";}
    bool TorsoContact(CombatHit hit)
    {
        int triangle=hit.Face*3;if(triangle<0||triangle+2>=hit.Triangles.Length)return false;
        if(hit.Animal!=null)
        {
            var animal=hit.Animal;var skin=AnimalSurface(animal);if(!wildlifeSkeletons.TryGetValue(animal.Spawn.Profile.slug,out var skeleton))return false;
            if(!bleedingTorsoBones.TryGetValue(skeleton.slug,out var torsoBones))
            {
                var bones=skeleton.bones;torsoBones=bones.Select(b=>TorsoBone(b.name)).ToArray();
                int head=Array.FindIndex(bones,b=>b.name.IndexOf("head",StringComparison.OrdinalIgnoreCase)>=0);var axial=new HashSet<int>();
                for(int at=head,guard=0;at>=0&&at<bones.Length&&guard++<bones.Length;at=bones[at].parent)axial.Add(at);
                // Generic Joint_XX rigs still expose the shoulder through the
                // two limb branches from their pelvis-to-head chain.
                int shoulder=-1;
                for(int at=head>=0?bones[head].parent:-1,guard=0;at>=0&&at<bones.Length&&guard++<bones.Length;at=bones[at].parent)
                    if(Enumerable.Range(0,bones.Length).Count(i=>bones[i].parent==at&&!axial.Contains(i))>=2){shoulder=at;break;}
                for(int at=shoulder,guard=0;at>=0&&at<bones.Length&&guard++<bones.Length;at=bones[at].parent)torsoBones[at]=true;
                bleedingTorsoBones[skeleton.slug]=torsoBones;
            }
            var weights=new float[skeleton.bones.Length];
            for(int k=0;k<3;k++){int vertex=hit.Triangles[triangle+k];for(int j=0;j<4;j++){int a=(int)skin.Joints[vertex][j],b=(int)skin.ExtraJoints[vertex][j];if(a>=0&&a<weights.Length)weights[a]+=skin.Weights[vertex][j];if(b>=0&&b<weights.Length)weights[b]+=skin.ExtraWeights[vertex][j];}}
            int owner=0;for(int i=1;i<weights.Length;i++)if(weights[i]>weights[owner])owner=i;return weights.Length>0&&torsoBones[owner];
        }
        var renderer=hit.HumanRenderer;if(renderer==null||renderer.sharedMesh==null)return false;
        var humanBones=renderer.bones;var humanWeights=renderer.sharedMesh.boneWeights;float torso=0,total=0;
        if(hit.Triangles.Skip(triangle).Take(3).Any(i=>i<0||i>=humanWeights.Length))return false;
        for(int k=0;k<3;k++)
        {
            var w=humanWeights[hit.Triangles[triangle+k]];
            void Add(int bone,float weight){total+=weight;if(bone>=0&&bone<humanBones.Length&&TorsoBone(humanBones[bone].name))torso+=weight;}
            Add(w.boneIndex0,w.weight0);Add(w.boneIndex1,w.weight1);Add(w.boneIndex2,w.weight2);Add(w.boneIndex3,w.weight3);
        }
        return torso>total*.5;
    }
    void RegisterCombatWound(CombatHit hit,Possession weapon,double damage,Vector3 direction,double woundScale=1)
    {
        var profile=ItemUseRules.Profile(weapon);if(profile.Penetration<.15||profile.Primary==ItemPrimaryUse.Blunt||hit?.Vertices==null)return;
        if(hit.Animal!=null&&FaunaBlood.Kind(hit.Animal.Spawn.Profile.slug)!=FaunaBloodKind.Red)return;
        if(hit.Human==humanPlayer&&!SurvivalActive)return;
        double maximum=hit.Animal?.MaximumHealth??100;
        double depth=profile.Primary==ItemPrimaryUse.Thrust?.04+profile.Penetration*.2:.02+profile.Penetration*.1*Math.Min(2,profile.EnergyJ/30);
        depth*=woundScale;
        var inside=new Ray(hit.Point+direction.normalized*.006f,direction.normalized);
        for(int i=0;i<hit.Triangles.Length;i+=3)
        {
            int a=hit.Triangles[i],b=hit.Triangles[i+1],c=hit.Triangles[i+2];
            if(FaunaCollisionSurface.RayTriangle(inside,hit.Vertices[a],hit.Vertices[b],hit.Vertices[c],(float)depth,out float d,out _,out _)&&d>.001)depth=d;
        }
        BleedingState wound;
        if(hit.Animal!=null)wound=hit.Animal.Bleeding??(hit.Animal.Bleeding=new BleedingState());
        else if(hit.Human==humanPlayer)wound=Vitals.Bleeding??(Vitals.Bleeding=new BleedingState());
        else wound=hit.Human.Bleeding??(hit.Human.Bleeding=new BleedingState());
        BleedingRules.Wound(wound,damage*woundScale/Math.Max(1,maximum),profile.Penetration*woundScale,Math.Max(.05,-Vector3.Dot(direction.normalized,hit.Normal)),depth,TorsoContact(hit));wound.LastUpdatedDays=PlayerRules.SolarDays;
        if(hit.Animal!=null)hit.Animal.Wanted=true;
    }
    void AdvanceWound(BleedingState wound,double seconds,double activity)
    {BleedingRules.Advance(wound,seconds,activity);wound.LastUpdatedDays=PlayerRules.SolarDays;}
    void UpdateCombatBleeding()
    {
        if(!Ready||paused||mapOpen||ecologyOpen||chatOpen)return;
        double dt=LocalSceneDelta,now=Time.unscaledTimeAsDouble;
        if(SurvivalActive&&!Vitals.Dead&&Vitals.Bleeding!=null)
        {
            AdvanceWound(Vitals.Bleeding,dt,huntingSpeed/6);Vitals.Health=Math.Min(Vitals.Health,BleedingRules.HealthLimit(Vitals.Bleeding,100));
            if(Vitals.Dead)Vitals.DeathCause=PlayerDeathCause.Combat;
            DropBloodSign(ulong.MaxValue,Vitals.Bleeding,Position,0,now,"human",heading);
        }
        foreach(var animal in animals.Values)
        {
            if(animal.Dead||animal.Bleeding==null)continue;
            AdvanceWound(animal.Bleeding,dt,animal.Speed/Math.Max(.1,animal.Spawn.Profile.runMps));
            double health=BleedingRules.HealthLimit(animal.Bleeding,animal.MaximumHealth);
            if(health<=0)DamageAnimal(animal,animal.Health+.001,animal.Renderer.bounds.center,Vector3.up,0,false);else animal.Health=Math.Min(animal.Health,health);
            DropBloodSign(animal.Spawn.Id,animal.Bleeding,animal.Planet,(int)FaunaBlood.Kind(animal.Spawn.Profile.slug),now,animal.Spawn.Profile.slug,animal.Heading);
        }
        foreach(var human in humanNpcs)
        {
            if(human.Health<=0||human.Bleeding==null)continue;
            AdvanceWound(human.Bleeding,dt,human.Speed/6);double health=BleedingRules.HealthLimit(human.Bleeding,100);
            if(health<=0)DamageHuman(human,human.Health+.001,null,Vector3.up,woundOnly:true);else human.Health=Math.Min(human.Health,health);
            human.TargetSpeed=Math.Min(human.TargetSpeed,6*(float)BleedingRules.Mobility(human.Bleeding));
            DropBloodSign((ulong)(0xf000000000000000UL+(uint)human.Id),human.Bleeding,human.Planet,0,now,"human",human.Root.transform.localEulerAngles.y);
        }
        if(now>=remoteBleedingAt&&wildlifeRecords!=null)
        {
            remoteBleedingAt=now+1;
            foreach(var record in wildlifeRecords.Values)
            {
                if(record.Dead||record.Bleeding==null||animals.ContainsKey(record.Id))continue;
                double elapsed=Math.Max(0,(PlayerRules.SolarDays-record.Bleeding.LastUpdatedDays)*PlayerRules.Settings.RealMinutesPerDay*60);
                AdvanceWound(record.Bleeding,Math.Min(1e9,elapsed),0);record.Health=Math.Min(record.Health,BleedingRules.HealthLimit(record.Bleeding,record.MaximumHealth));
            }
        }
    }
    void DropBloodSign(ulong id,BleedingState wound,V at,int kind,double now,string species,double localHeading)
    {
        if(wound.Rate<.000025||bloodDropAt.TryGetValue(id,out double due)&&now<due)return;
        bloodDropAt[id]=now+Math.Max(.6,Math.Min(3,.003/Math.Max(.0001,wound.Rate)));
        Wildlife.BloodSigns=Wildlife.BloodSigns??new List<BloodSign>();
        double angle=localHeading*Math.PI/180;
        var sign=new BloodSign{Position=at,Direction=V.Tangent(at,frame.East*Math.Sin(angle)+frame.North*Math.Cos(angle)),SourceId=id,Species=species,
            SizeM=Math.Max(.035,Math.Min(.22,.025+Math.Sqrt(wound.Rate)*1.6)),CreatedDays=PlayerRules.SolarDays,WeatherDays=weatherDays,Kind=kind};
        if(id==ulong.MaxValue&&TryCaveFloor(motion.X,motion.Z,motion.Y-TerrainMotion.EyeHeightM,out double caveFloor,out _,out var cave))
        {sign.CaveSystemId=cave.Id;sign.CaveFloorElevationM=CaveAbsoluteFloor(motion.X,motion.Z,caveFloor);}
        // Stationary bleeding pools into the last spot rather than accumulating
        // thousands of identical overlapping decals.
        var prior=Wildlife.BloodSigns.LastOrDefault();
        if(HuntingEvidence.CanPool(prior,sign,frame.RadiusM)){prior.SizeM=Math.Max(prior.SizeM,sign.SizeM);prior.CreatedDays=sign.CreatedDays;prior.WeatherDays=sign.WeatherDays;}
        else {if(Wildlife.BloodSigns.Count>=HuntingEvidence.BloodCapacity)Wildlife.BloodSigns.RemoveAt(0);Wildlife.BloodSigns.Add(sign);}bloodMeshDirty=true;
    }
    readonly List<BloodSign> bloodVisible=new List<BloodSign>(1024);
    readonly List<Vector3> bloodVertices=new List<Vector3>(4096);
    readonly List<Vector2> bloodUvs=new List<Vector2>(4096),bloodExposure=new List<Vector2>(4096);
    readonly List<Color> bloodColours=new List<Color>(4096);
    readonly List<int> bloodTriangles=new List<int>(6144);
    int bloodBuildCursor=-1;
    void UpdateBloodSigns()
    {
        if(!Ready)return;double now=Time.unscaledTimeAsDouble;
        bool moved=!ReferenceEquals(bloodMeshFrame,frame)||bloodMeshOriginX!=originX||bloodMeshOriginZ!=originZ;
        if(bloodBuildCursor<0)
        {
            if(!moved&&!bloodMeshDirty&&bloodGroundRevision==scatterGroundRevision&&(Position-bloodMeshObserver).Length*frame.RadiusM<8&&now<bloodMeshExpiryAt)return;
            if(!moved&&now<bloodMeshAt)return;bloodMeshAt=now+.5;bloodMeshExpiryAt=now+10;
            var signs=Wildlife.BloodSigns;if(signs==null||signs.Count==0){bloodTraceMesh?.Clear();return;}
            signs.RemoveAll(s=>PlayerRules.SolarDays-s.CreatedDays>HuntingEvidence.MaximumBloodAgeDays);
            bloodVisible.Clear();foreach(var sign in signs)if((sign.Position-Position).Length*frame.RadiusM<65)bloodVisible.Add(sign);
            V observer=Position;bloodVisible.Sort((a,b)=>(a.Position-observer).Length.CompareTo((b.Position-observer).Length));
            if(bloodVisible.Count>1024)bloodVisible.RemoveRange(1024,bloodVisible.Count-1024);
            bloodVertices.Clear();bloodUvs.Clear();bloodExposure.Clear();bloodColours.Clear();bloodTriangles.Clear();bloodBuildCursor=0;bloodMeshDirty=false;
            if(bloodTraceRoot!=null){if(bloodMeshFrame!=frame)bloodTraceRoot.SetActive(false);else bloodTraceRoot.transform.localPosition=new Vector3((float)(bloodMeshOriginX-originX),0,(float)(bloodMeshOriginZ-originZ));}
            bloodMeshFrame=frame;bloodMeshOriginX=originX;bloodMeshOriginZ=originZ;
        }
        if(bloodMeshFrame!=frame||bloodMeshOriginX!=originX||bloodMeshOriginZ!=originZ){bloodBuildCursor=-1;bloodMeshDirty=true;return;}
        long started=System.Diagnostics.Stopwatch.GetTimestamp();
        while(bloodBuildCursor<bloodVisible.Count)
        {
            var sign=bloodVisible[bloodBuildCursor++];
            ulong key=HuntingEvidence.SampleId(sign.SourceId==0?1:sign.SourceId,1+(ulong)(sign.CreatedDays*864000),0)^0x96a79b3541817a61UL;
            double wind=0;var water=sign.CaveSystemId==0?HuntingWeather(key,sign.Position,sign.WeatherDays,out wind):default;
            float alpha=(float)HuntingEvidence.Visibility(sign,PlayerRules.SolarDays,water.RainMm,water.SnowWaterMm,wind);
            if(alpha>.01f)
            {
                TerrainHandoff.Coordinates(frame,sign.Position,out double x,out double z);
                double floor=sign.CaveSystemId==0?VisibleGround(x,z,Ground(x,z)):SavedCaveFloor(sign.CaveSystemId,sign.CaveFloorElevationM,x,z);
                var center=new Vector3((float)(x-originX),(float)floor+.012f,(float)(z-originZ));
                var pigment=BloodPigment(sign.Kind==0?"human":sign.Kind==1?"bees-guild":"orb-weaving-spiders-guild");pigment.a=alpha;
                float phase=(Rng.Mix(unchecked((uint)sign.SourceId^(uint)D.M(sign.Position.X*1e9)^(uint)D.M(sign.Position.Y*1e9)*2654435761u))%65536)*(Mathf.PI*2/65536);
                int first=bloodVertices.Count;
                for(int k=0;k<4;k++)
                {
                    var point=center+new Vector3((k%2==0?-1:1)*(float)sign.SizeM,0,(k<2?-1:1)*(float)sign.SizeM);
                    double y=sign.CaveSystemId==0?VisibleGround(point.x+originX,point.z+originZ,floor):SavedCaveFloor(sign.CaveSystemId,sign.CaveFloorElevationM,point.x+originX,point.z+originZ);
                    point.y=(float)y+.012f;bloodVertices.Add(point);bloodUvs.Add(new Vector2(k%2,k/2));bloodExposure.Add(new Vector2(CaveSky(sign.CaveSystemId,sign.Position),phase));bloodColours.Add(pigment);
                }
                bloodTriangles.Add(first);bloodTriangles.Add(first+2);bloodTriangles.Add(first+1);bloodTriangles.Add(first+1);bloodTriangles.Add(first+2);bloodTriangles.Add(first+3);
            }
            if((System.Diagnostics.Stopwatch.GetTimestamp()-started)*1000d/System.Diagnostics.Stopwatch.Frequency>.65)break;
        }
        if(bloodBuildCursor!=bloodVisible.Count)return;
        if(bloodTraceRoot==null&&bloodVertices.Count==0)
        {bloodBuildCursor=-1;bloodMeshObserver=Position;bloodGroundRevision=scatterGroundRevision;return;}
        if(bloodTraceRoot==null)
        {
            bloodTraceRoot=new GameObject("Ground blood signs",typeof(MeshFilter),typeof(MeshRenderer));bloodTraceRoot.layer=30;bloodTraceRoot.transform.SetParent(transform,false);
            bloodTraceMesh=new Mesh{name="Nearby blood trail"};bloodTraceMesh.MarkDynamic();bloodTraceRoot.GetComponent<MeshFilter>().sharedMesh=bloodTraceMesh;
            bloodTraceMaterial=new Material(Resources.Load<Shader>("WorldGenBloodTrace"));var renderer=bloodTraceRoot.GetComponent<MeshRenderer>();renderer.sharedMaterial=bloodTraceMaterial;renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        bloodTraceMesh.Clear();bloodTraceMesh.SetVertices(bloodVertices);bloodTraceMesh.SetUVs(0,bloodUvs);bloodTraceMesh.SetUVs(1,bloodExposure);bloodTraceMesh.SetColors(bloodColours);bloodTraceMesh.SetTriangles(bloodTriangles,0);bloodTraceMesh.RecalculateBounds();
        bloodTraceRoot.transform.localPosition=Vector3.zero;bloodTraceRoot.SetActive(true);bloodBuildCursor=-1;bloodMeshObserver=Position;bloodGroundRevision=scatterGroundRevision;
    }
    void DisposeBloodSigns()
    {if(bloodTraceRoot!=null)Destroy(bloodTraceRoot);if(bloodTraceMesh!=null)Destroy(bloodTraceMesh);if(bloodTraceMaterial!=null)Destroy(bloodTraceMaterial);bloodTraceRoot=null;bloodTraceMesh=null;bloodTraceMaterial=null;bloodDropAt.Clear();}
}
