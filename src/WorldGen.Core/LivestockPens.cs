using System;
using System.Collections.Generic;

namespace WorldGen.Core
{
    public static class LivestockPens
    {
        public const double HeightM=1.35,GateWidthM=1.2;
        public static BuildingFootprint Outline(CampBlueprint p)=>p.Footprint??BuildingFootprint.Rectangle(p.WidthM,p.DepthM);
        public static List<CampComponent> Components(CampBlueprint p)
        {
            var result=new List<CampComponent>();int sequence=0;double w=p.WidthM*.5,d=p.DepthM*.5;
            double Floor(V at)=>CampBlueprints.FloorAt(p,at.X,at.Z);
            void Wood(V a,V b,double width,bool post=false)
                =>result.Add(new CampComponent{Key="pen-wood-"+sequence++,Name=post?"Fence post":"Fence rail",Kind=post?CampPartKind.Post:CampPartKind.Beam,Stage=0,Points=new[]{a,b},LengthM=(b-a).Length,WidthM=width,Seconds=post?180:90});
            void Panel(V a,V b,bool gate=false)
            {
                if(gate&&p.GateOpen)
                {var delta=b-a;b=a+new V(-delta.Z,0,delta.X);}
                double floor=Math.Max(Floor(a),Floor(b));
                var lowA=new V(a.X,floor+.08,a.Z);var lowB=new V(b.X,floor+.08,b.Z);
                var highA=new V(a.X,floor+HeightM,a.Z);var highB=new V(b.X,floor+HeightM,b.Z);
                for(int rail=0;rail<3;rail++)Wood(lowA+new V(0,.18+rail*.45,0),lowB+new V(0,.18+rail*.45,0),.035);
                result.Add(new CampComponent{Key="pen-tie-"+sequence++,Name=gate?"Gate hinges and latch lashings":"Fence lashings",Kind=CampPartKind.Binding,Stage=1,Points=new[]{highA,highB},Kg=gate?.12:.045,Seconds=gate?180:90});
                result.Add(new CampComponent{Key="pen-screen-"+sequence++,Name=gate?"Woven livestock gate":"Woven livestock fence",Kind=CampPartKind.Reedwork,Stage=2,Points=new[]{lowA,lowB,highB,highA},Kg=(b-a).Length*.65,Seconds=180+(b-a).Length*75});
            }
            void Run(V a,V b)
            {
                int bays=Math.Max(1,(int)Math.Ceiling((b-a).Length/1.8));
                for(int i=0;i<bays;i++)
                {
                    var x=a+(b-a)*(i/(double)bays);var z=a+(b-a)*((i+1d)/bays);
                    Wood(new V(x.X,Floor(x)-.3,x.Z),new V(x.X,Floor(x)+HeightM+.05,x.Z),.06,true);Panel(x,z);
                }
            }
            Run(new V(-w,0,-d),new V(w,0,-d));Run(new V(w,0,-d),new V(w,0,d));
            Run(new V(w,0,d),new V(GateWidthM*.5,0,d));
            Run(new V(-GateWidthM*.5,0,d),new V(-w,0,d));Run(new V(-w,0,d),new V(-w,0,-d));
            foreach(double x in new[]{-GateWidthM*.5,GateWidthM*.5})
            {var at=new V(x,0,d);Wood(new V(x,Floor(at)-.3,d),new V(x,Floor(at)+HeightM+.05,d),.065,true);}
            Panel(new V(-GateWidthM*.5,0,d),new V(GateWidthM*.5,0,d),true);
            return result;
        }
        public static bool Contains(CampBlueprint p,double x,double z,double clearance=.35)
            =>p?.Design==CampDesign.LivestockPen&&Math.Abs(x)<=p.WidthM*.5-clearance&&Math.Abs(z)<=p.DepthM*.5-clearance;
        public static V Clamp(CampBlueprint p,double x,double z,double clearance=.45)
            =>new V(D.Clamp(x,-p.WidthM*.5+clearance,p.WidthM*.5-clearance),0,D.Clamp(z,-p.DepthM*.5+clearance,p.DepthM*.5-clearance));
    }
}
