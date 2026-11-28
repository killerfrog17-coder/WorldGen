using System;
using System.Collections.Generic;
using System.Linq;
namespace WorldGen.Core
{
    // Construction and local interception geometry only. Fish remain existing
    // wildlife individuals; no catch timer or offscreen food ledger is created.
    public static class MesolithicWaterworks
    {
        public static List<CampComponent> CanoeComponents(CampBlueprint plan)
            =>new List<CampComponent>{new CampComponent{Key="dugout-hull",Name="Hew and hollow the log hull",Kind=CampPartKind.Hull,Stage=0,LengthM=plan.DepthM,WidthM=plan.WidthM,Seconds=21600*plan.DepthM/3,Points=new[]{new V(0,.25,-plan.DepthM*.5),new V(0,.25,plan.DepthM*.5)}}};
        public static bool SuitableHull(CampBlueprint plan,CampComponent part,Possession item)
            =>plan.Design==CampDesign.DugoutCanoe&&item!=null&&WoodCrafting.Wood(item)&&item.WoodSoundness>=.75&&item.WoodStraightness>=.65&&item.UseDamage<.8&&item.HeightM+.035>=part.LengthM&&item.WidthM>=part.WidthM&&item.DepthM>=part.WidthM*.8&&item.MassKg>=RetainedHullMass(plan)*.9;
        public static double RetainedHullMass(CampBlueprint plan)
            =>Math.PI*plan.WidthM*plan.WidthM*.25*plan.DepthM*620*.22;
        public static void FinishHull(CampBlueprint plan)
        {
            if(plan.Design!=CampDesign.DugoutCanoe)return;
            var definition=CanoeComponents(plan)[0];var state=CampBlueprints.State(plan,definition);
            if(state==null||state.WorkSeconds+1e-8<definition.Seconds||state.Materials.Count!=1)return;
            // Carved waste leaves the hull. Keep the supplied timber's identity,
            // species and material provenance, never substitute a new boat item.
            var log=state.Materials[0];double mass=Math.Min(log.MassKg,RetainedHullMass(plan));
            if(log.MassKg!=mass){log.MassKg=mass;plan.Revision++;}
        }
        public static V[] HullQuads(CampBlueprint plan)
        {
            const int stations=12,arcs=12;var quads=new List<V>();
            V Point(int station,int arc,bool inner)
            {
                double z=station/(double)stations*2-1,a=arc/(double)arcs*Math.PI,shape=.18+.82*Math.Sqrt(Math.Max(0,1-z*z));
                return new V(Math.Cos(a)*(plan.WidthM*.5-(inner?.06:0))*shape,.5-Math.Sin(a)*(inner?.36:.43),z*plan.DepthM*(inner?.45:.5));
            }
            void Quad(V a,V b,V c,V d){quads.Add(a);quads.Add(b);quads.Add(c);quads.Add(d);}
            for(int station=0;station<stations;station++)
            {
                for(int arc=0;arc<arcs;arc++)
                {
                    Quad(Point(station,arc,false),Point(station+1,arc,false),Point(station+1,arc+1,false),Point(station,arc+1,false));
                    Quad(Point(station,arc+1,true),Point(station+1,arc+1,true),Point(station+1,arc,true),Point(station,arc,true));
                }
                Quad(Point(station,0,true),Point(station+1,0,true),Point(station+1,0,false),Point(station,0,false));
                Quad(Point(station,arcs,false),Point(station+1,arcs,false),Point(station+1,arcs,true),Point(station,arcs,true));
            }
            foreach(int end in new[]{0,stations})
            {
                for(int arc=0;arc<arcs;arc++)Quad(Point(end,arc,false),Point(end,arc+1,false),Point(end,arc+1,true),Point(end,arc,true));
                Quad(Point(end,0,false),Point(end,0,true),Point(end,arcs,true),Point(end,arcs,false));
            }
            return quads.ToArray();
        }
        public static List<CampComponent> WeirComponents(CampBlueprint plan)
        {
            var parts=new List<CampComponent>();int id=0;double w=plan.WidthM,d=plan.DepthM;
            void Post(double x,double z)
            {
                double floor=CampBlueprints.FloorAt(plan,x,z);
                parts.Add(new CampComponent{Key="weir"+id++,Name="Driven weir stake",Kind=CampPartKind.Post,Stage=0,Points=new[]{new V(x,floor-.18,z),new V(x,floor+.9,z)},LengthM=1.08,WidthM=.035,Seconds=300});
            }
            void Fence(V from,V to)
            {
                int bays=Math.Max(1,(int)Math.Ceiling((to-from).Length/.45));
                for(int i=0;i<=bays;i++){var point=from+(to-from)*(i/(double)bays);Post(point.X,point.Z);}
                for(int i=0;i<bays;i++)
                {
                    V a=from+(to-from)*(i/(double)bays),b=from+(to-from)*((i+1d)/bays);double fa=CampBlueprints.FloorAt(plan,a.X,a.Z),fb=CampBlueprints.FloorAt(plan,b.X,b.Z);
                    parts.Add(new CampComponent{Key="weir"+id++,Name="Woven reed guide",Kind=CampPartKind.Reedwork,Stage=1,Points=new[]{new V(a.X,fa+.05,a.Z),new V(b.X,fb+.05,b.Z),new V(b.X,fb+.78,b.Z),new V(a.X,fa+.78,a.Z)},LengthM=(b-a).Length,Kg=(b-a).Length*1.5,Seconds=420});
                    parts.Add(new CampComponent{Key="weir"+id++,Name="Weir lashing",Kind=CampPartKind.Binding,Stage=2,Points=new[]{new V(a.X,fa+.65,a.Z)},Kg=.025,Seconds=120});
                }
            }
            double throat=w*.08;
            Fence(new V(-w*.5,0,-d*.5),new V(-throat,0,d*.12));
            Fence(new V(w*.5,0,-d*.5),new V(throat,0,d*.12));
            Fence(new V(-throat,0,d*.12),new V(-w*.17,0,d*.45));
            Fence(new V(w*.17,0,d*.45),new V(throat,0,d*.12));
            Fence(new V(-w*.17,0,d*.45),new V(w*.17,0,d*.45));
            return parts.OrderBy(p=>p.Stage).ToList();
        }
        public static bool WeirWater(LocalWaterKind kind,double depth)
            =>(kind==LocalWaterKind.River||kind==LocalWaterKind.Lake)&&double.IsFinite(depth)&&depth>=.12&&depth<=.75;
        public static V CatchOffset(CampBlueprint plan)=>new V(0,0,plan.DepthM*.29);
        public static bool CanIntercept(CampBlueprint plan,double localX,double localZ,double massKg,double waterDepth)
            =>plan.Design==CampDesign.FishWeir&&massKg>0&&massKg<=6&&waterDepth>=.12&&waterDepth<=.75&&Math.Abs(localX)<=plan.WidthM*.15&&localZ>=plan.DepthM*.1&&localZ<=plan.DepthM*.43;
    }
}
