using System;
using System.Collections.Generic;
using System.Linq;

namespace WorldGen.Core
{
    // The same finite components, construction work, saved parts, collision
    // surfaces and drawn polygon contract as the earlier houses.
    public static class LaterDwellings
    {
        public static double Eaves(CampBlueprint p)=>p.BuildingEra>=3?2.8:2.5;
        public static double Peak(CampBlueprint p)=>Eaves(p)+(p.BuildingEra>=3?2:1.6);
        public static void FitPlan(CampBlueprint p,int residents)
        {
            p.Design=CampDesign.FreeformHouse;p.RoofEntry=false;
            p.WidthM=Math.Max(5.5,Math.Min(8,p.WidthM+1));p.DepthM=Math.Max(7,Math.Min(10,p.DepthM+1.5));
            double w=p.WidthM*.5,d=p.DepthM*.5;
            // A recessed service bay is occupied polygon, never an enclosing
            // rectangular parcel. Later adjoining buildings can use its void.
            bool recessed=Rng.Value(p.LayoutSeed,"house-service-bay",0)>.6&&residents>=3;
            p.Footprint=recessed?BuildingFootprint.Polygon(new V(-w,0,-d),new V(w,0,-d),new V(w,0,d*.25),new V(w*.45,0,d*.25),new V(w*.45,0,d),new V(-w,0,d)):
                BuildingFootprint.Rectangle(p.WidthM,p.DepthM);
        }
        public static double Roof(CampBlueprint p,V at)=>PermanentDwellings.Floor(p)+(p.FlatRoof?Eaves(p):Eaves(p)+(Peak(p)-Eaves(p))*Math.Max(0,1-Math.Abs(at.X)/(p.WidthM*.5)));
        static List<V> Clip(List<V> polygon,bool right)
        {
            var result=new List<V>();for(int i=0;i<polygon.Count;i++)
            {var a=polygon[i];var b=polygon[(i+1)%polygon.Count];bool ain=right?a.X>=0:a.X<=0,bin=right?b.X>=0:b.X<=0;if(ain)result.Add(a);if(ain!=bin)result.Add(a+(b-a)*(-a.X/(b.X-a.X)));}return result;
        }
        public static List<CampComponent> Components(CampBlueprint p)
        {
            p.Footprint??=BuildingFootprint.Rectangle(p.WidthM,p.DepthM);var outline=p.Footprint.Vertices;var faces=p.Footprint.Triangulate();var result=new List<CampComponent>();int seq=0;
            double floor=PermanentDwellings.Floor(p),eaves=floor+Eaves(p);V At(V q,double y)=>new V(q.X,y,q.Z);
            void Member(V a,V b,double width,string name="Joined timber",CampPartKind kind=CampPartKind.Beam)
            {if((a-b).Length<.02)return;result.Add(new CampComponent{Key="later-frame-"+seq++,Name=name,Kind=kind,Stage=1,Points=new[]{a,b},LengthM=(b-a).Length,WidthM=width,Seconds=600+(b-a).Length*120});}
            void Panel(V a,V b,double low,double high,string name="Wall",bool gable=false)
            {
                if((b-a).Length<.03||high-low<.02)return;
                if(gable&&a.X*b.X<-.000001){var middle=a+(b-a)*(-a.X/(b.X-a.X));Panel(a,middle,low,high,name,true);Panel(middle,b,low,high,name,true);return;}
                double topA=gable?Roof(p,a):high,topB=gable?Roof(p,b):high;
                double area=(b-a).Length*((topA+topB)*.5-low);
                if(area<=0)return;
                result.Add(new CampComponent{Key="later-wall-"+seq++,Name=name,Kind=CampPartKind.Wall,Stage=2,Points=new[]{At(a,low),At(b,low),At(b,topB),At(a,topA)},WidthM=NeolithicConstruction.WallWidth(p.Wall),Kg=area*NeolithicConstruction.WallKgPerM2(p.Wall),Seconds=area*(p.Wall==CampWall.Stone?900:360)});
            }
            int door=PermanentDwellings.EntranceEdge(p);
            for(int i=0;i<outline.Length;i++)
            {
                V a=outline[i],b=outline[(i+1)%outline.Length],delta=b-a;double length=delta.Length;var along=delta/length;
                Member(At(a,Math.Min(floor-.15,PermanentDwellings.GroundAt(p,a.X,a.Z)-.12)),At(a,eaves),.18,"Mortised wall post",CampPartKind.Post);
                Member(At(a,eaves),At(b,eaves),.17,"Wall plate");Member(At(a,floor+.16),At(b,floor+.16),.16,"Sill beam");
                int bays=Math.Max(1,(int)Math.Ceiling(length/2.3));
                for(int j=1;j<bays;j++){var q=a+delta*(j/(double)bays);Member(At(q,floor+.1),At(q,eaves),.13,"Wall stud",CampPartKind.Post);}
                if(p.BuildingEra>=3&&p.Wall==CampWall.Daub)
                    for(int j=0;j<bays;j++){var x=a+delta*(j/(double)bays);var y=a+delta*((j+1d)/bays);Member(At(x,floor+.24),At(y,eaves-.15),.095,"Braced timber frame");}
                double openingWidth=i==door?1.1:length>=3.3?.75:0;
                if(openingWidth>0)
                {
                    var c=(a+b)*.5;var left=c-along*(openingWidth*.5);var right=c+along*(openingWidth*.5);
                    double sill=i==door?floor:floor+1.25,head=i==door?floor+1.95:floor+2.05;
                    Panel(a,left,floor,eaves);Panel(right,b,floor,eaves);if(i!=door)Panel(left,right,floor,sill);
                    Panel(left,right,head,eaves);Member(At(left,head),At(right,head),.13,i==door?"Door lintel":"Window lintel");
                    Member(At(left,sill),At(left,head),.09,"Opening jamb");Member(At(right,sill),At(right,head),.09,"Opening jamb");
                    if(i!=door)Member(At(left,sill),At(right,sill),.1,"Window sill");
                }
                else Panel(a,b,floor,eaves);
                if(!p.FlatRoof)Panel(a,b,eaves,floor+Peak(p),"Gable infill",true);
                if(p.StoneFootings)
                    result.Add(new CampComponent{Key="later-footing-"+i,Name="Stone foundation",Kind=CampPartKind.Wall,Stage=0,Points=new[]{At(a,Math.Min(floor-.25,PermanentDwellings.GroundAt(p,a.X,a.Z)-.1)),At(b,Math.Min(floor-.25,PermanentDwellings.GroundAt(p,b.X,b.Z)-.1)),At(b,floor+.12),At(a,floor+.12)},WidthM=.4,Kg=length*.4*1800,Seconds=length*1200});
            }
            var groundFaces=new List<V>();var roofFaces=new List<V>();
            for(int i=0;i<faces.Length;i+=3)
            {
                var tri=new List<V>{outline[faces[i]],outline[faces[i+1]],outline[faces[i+2]]};
                groundFaces.AddRange(new[]{At(tri[0],floor),At(tri[1],floor),At(tri[2],floor),At(tri[2],floor)});
                foreach(bool right in new[]{false,true})
                {var cut=Clip(tri,right);for(int k=1;k+1<cut.Count;k++)roofFaces.AddRange(new[]{At(cut[0],Roof(p,cut[0])),At(cut[k],Roof(p,cut[k])),At(cut[k+1],Roof(p,cut[k+1])),At(cut[k+1],Roof(p,cut[k+1]))});}
            }
            result.Add(new CampComponent{Key="house-earth",Name="Level and compact the house floor",Kind=CampPartKind.Earthwork,Stage=0,Points=groundFaces.ToArray(),Seconds=p.Footprint.Area*300});
            result.Add(new CampComponent{Key="later-floor",Name="Floor mats",Kind=CampPartKind.Floor,Stage=2,Points=groundFaces.ToArray(),Kg=p.Footprint.Area*.6,Seconds=p.Footprint.Area*90});
            result.Add(new CampComponent{Key="later-roof",Name=p.FlatRoof?"Reed roof deck":"Overlapping roof thatch",Kind=CampPartKind.Cover,Stage=3,Points=roofFaces.ToArray(),Kg=p.Footprint.Area*CampBlueprints.CoverKg(p.Cover)*1.2,Seconds=p.Footprint.Area*180});
            if(p.FlatRoof)result.Add(new CampComponent{Key="later-roof-earth",Name="Packed earth roof",Kind=CampPartKind.RoofEarth,Stage=3,Points=roofFaces.Select(v=>v+new V(0,.08,0)).ToArray(),Kg=p.Footprint.Area*65,Seconds=p.Footprint.Area*300});
            for(double z=-p.DepthM*.5;z<=p.DepthM*.5+.01;z+=1.4)
            {
                var hits=new List<double>();for(int i=0;i<outline.Length;i++){var a=outline[i];var b=outline[(i+1)%outline.Length];if((a.Z<=z&&b.Z>z)||(b.Z<=z&&a.Z>z))hits.Add(a.X+(b.X-a.X)*(z-a.Z)/(b.Z-a.Z));}hits.Sort();
                for(int i=0;i+1<hits.Count;i+=2){var a=new V(hits[i],0,z);var b=new V(hits[i+1],0,z);var mid=new V(Math.Max(a.X,Math.Min(b.X,0)),0,z);Member(At(a,eaves),At(b,eaves),.13,"Roof tie beam");Member(At(a,eaves),At(mid,Roof(p,mid)),.1,"Rafter");Member(At(mid,Roof(p,mid)),At(b,eaves),.1,"Rafter");}
            }
            // A separated rear sleeping/store room with a real passage. The
            // outline is intersected, so a recessed plan never gets a floating wall.
            double partition=-p.DepthM*.13;var intersections=new List<double>();
            for(int i=0;i<outline.Length;i++){var a=outline[i];var b=outline[(i+1)%outline.Length];if((a.Z<=partition&&b.Z>partition)||(b.Z<=partition&&a.Z>partition))intersections.Add(a.X+(b.X-a.X)*(partition-a.Z)/(b.Z-a.Z));}
            intersections.Sort();for(int i=0;i+1<intersections.Count;i+=2){double a=intersections[i],b=intersections[i+1],middle=(a+b)*.5;Panel(new V(a,0,partition),new V(middle-.55,0,partition),floor,eaves-.15,"Room partition");Panel(new V(middle+.55,0,partition),new V(b,0,partition),floor,eaves-.15,"Room partition");Member(new V(middle-.55,floor+1.95,partition),new V(middle+.55,floor+1.95,partition),.11,"Inner doorway lintel");}
            return result.OrderBy(c=>c.Stage).ToList();
        }
    }
}
