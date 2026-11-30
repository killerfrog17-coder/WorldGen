using System;
using System.Collections.Generic;
using System.Linq;

namespace WorldGen.Core
{
    // The same finite components, construction work, saved parts, collision
    // surfaces and drawn polygon contract as the earlier houses.
    public static class LaterDwellings
    {
        public static double Eaves(CampBlueprint p)=>p.RulingHouseHall?4.2:p.CivicHall?3.9:p.BuildingEra>=3?2.8:2.5;
        public static double Peak(CampBlueprint p)=>Eaves(p)+(p.RulingHouseHall?3.2:p.CivicHall?2.9:p.BuildingEra>=3?2:1.6);
        public static V DoorHinge(CampBlueprint p)
        {
            var v=p.Footprint.Vertices;int edge=PermanentDwellings.EntranceEdge(p);var a=v[edge];var b=v[(edge+1)%v.Length];var along=(b-a).Unit;
            return (a+b)*.5-along*.55+new V(0,PermanentDwellings.Floor(p)+.06,0);
        }
        public static V DoorSpan(CampBlueprint p)
        {
            var v=p.Footprint.Vertices;int edge=PermanentDwellings.EntranceEdge(p);var span=(v[(edge+1)%v.Length]-v[edge]).Unit*1.04;
            return p.GateOpen?new V(span.Z,0,-span.X):span;
        }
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
        public static double Roof(CampBlueprint p,V at)=>PermanentDwellings.Floor(p)+(p.FlatRoof?Eaves(p):Eaves(p)+(Peak(p)-Eaves(p))*(1-Math.Abs(at.X)/(p.WidthM*.5)));
        public static BuildingFootprint RoofOutline(CampBlueprint p)
        {
            if(p.FlatRoof)return p.Footprint;
            var v=p.Footprint.Vertices;double area=0;for(int i=0;i<v.Length;i++)area+=v[i].X*v[(i+1)%v.Length].Z-v[(i+1)%v.Length].X*v[i].Z;
            double sign=area>=0?1:-1;var expanded=new V[v.Length];
            for(int i=0;i<v.Length;i++)
            {
                var a=(v[i]-v[(i+v.Length-1)%v.Length]).Unit;var b=(v[(i+1)%v.Length]-v[i]).Unit;
                var n1=new V(a.Z*sign,0,-a.X*sign);var n2=new V(b.Z*sign,0,-b.X*sign);
                var offset=(n1+n2)*(.28/Math.Max(.2,1+V.Dot(n1,n2)));if(offset.Length>.6)offset=offset.Unit*.6;expanded[i]=v[i]+offset;
            }
            try{return BuildingFootprint.Polygon(expanded);}catch(ArgumentException){return p.Footprint;}
        }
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
                var middle=(a+b)*.5;
                // The frame must have the same opening as its infill. Trim
                // real members, including their square cross-section, rather
                // than leaving an invisible stud/brace across an open door.
                void WallMember(V start,V end,double width,string name,CampPartKind kind=CampPartKind.Beam)
                {
                    if(i!=door){Member(start,end,width,name,kind);return;}
                    double margin=width*.7071067811865476+.005,low=0,high=1;
                    bool Axis(double at,double change,double min,double max)
                    {
                        if(Math.Abs(change)<1e-10)return at>=min&&at<=max;
                        double enter=(min-at)/change,leave=(max-at)/change;if(enter>leave)(enter,leave)=(leave,enter);
                        low=Math.Max(low,enter);high=Math.Min(high,leave);return low<=high;
                    }
                    double x=V.Dot(start-middle,along),dx=V.Dot(end-start,along);
                    if(!Axis(x,dx,-.55-margin,.55+margin)||!Axis(start.Y-floor,end.Y-start.Y,-margin,1.95+margin))
                    {Member(start,end,width,name,kind);return;}
                    if(low>0)Member(start,start+(end-start)*low,width,name,kind);
                    if(high<1)Member(start+(end-start)*high,end,width,name,kind);
                }
                Member(At(a,Math.Min(floor-.15,PermanentDwellings.GroundAt(p,a.X,a.Z)-.12)),At(a,eaves),.18,"Mortised wall post",CampPartKind.Post);
                Member(At(a,eaves),At(b,eaves),.17,"Wall plate");WallMember(At(a,floor+.16),At(b,floor+.16),.16,"Sill beam");
                int bays=Math.Max(1,(int)Math.Ceiling(length/(p.CivicHall?4.5:2.3)));
                for(int j=1;j<bays;j++){var q=a+delta*(j/(double)bays);WallMember(At(q,floor+.1),At(q,eaves),.13,"Wall stud",CampPartKind.Post);}
                if(p.BuildingEra>=3&&p.Wall==CampWall.Daub)
                    for(int j=0;j<bays;j++){var x=a+delta*(j/(double)bays);var y=a+delta*((j+1d)/bays);WallMember(At(x,floor+.24),At(y,eaves-.15),.095,"Braced timber frame");}
                void Bay(V a,V b,bool entrance)
                {
                double openingWidth=entrance?1.1:(b-a).Length>=3.3?(p.CivicHall?1.1:.75):0;
                if(openingWidth>0)
                {
                    var c=(a+b)*.5;var left=c-along*(openingWidth*.5);var right=c+along*(openingWidth*.5);
                    double sill=entrance?floor:floor+(p.CivicHall?1.4:1.25),head=entrance?floor+1.95:floor+(p.CivicHall?3.1:2.05);
                    Panel(a,left,floor,eaves);Panel(right,b,floor,eaves);if(!entrance)Panel(left,right,floor,sill);
                    Panel(left,right,head,eaves);Member(At(left,head+(entrance?.065:0)),At(right,head+(entrance?.065:0)),.13,entrance?"Door lintel":"Window lintel");
                    Member(At(left,sill),At(left,head),.09,"Opening jamb");Member(At(right,sill),At(right,head),.09,"Opening jamb");
                    if(!entrance)Member(At(left,sill),At(right,sill),.1,"Window sill");
                    else
                    {
                        // A boarded leaf on a timber pivot; its actual face is
                        // shared by rendering, collision and player targeting.
                        V hinge=DoorHinge(p),across=DoorSpan(p);
                        var edge=hinge+across;double height=1.84;
                        result.Add(new CampComponent{Key="later-door",Name="Planked timber door",Kind=CampPartKind.Door,Stage=3,Points=new[]{hinge,edge,edge+new V(0,height,0),hinge+new V(0,height,0)},WidthM=.025,Kg=24,Seconds=3600});
                    }
                }
                else Panel(a,b,floor,eaves);
                }
                if(p.CivicHall&&i!=door)
                    for(int bay=0;bay<bays;bay++)Bay(a+delta*(bay/(double)bays),a+delta*((bay+1d)/bays),false);
                else Bay(a,b,i==door);
                if(!p.FlatRoof)Panel(a,b,eaves,floor+Peak(p),"Gable infill",true);
                if(p.StoneFootings)
                {
                    void Footing(V first,V last,string suffix,double top)
                    {
                        double span=(last-first).Length;if(span<.02)return;
                        result.Add(new CampComponent{Key="later-footing-"+i+suffix,Name="Stone foundation",Kind=CampPartKind.Wall,Stage=0,Points=new[]{At(first,Math.Min(floor-.25,PermanentDwellings.GroundAt(p,first.X,first.Z)-.1)),At(last,Math.Min(floor-.25,PermanentDwellings.GroundAt(p,last.X,last.Z)-.1)),At(last,top),At(first,top)},WidthM=.4,Kg=span*.4*1800,Seconds=span*1200});
                    }
                    if(i==door)
                    {
                        var left=middle-along*.55;var right=middle+along*.55;
                        Footing(a,left,"-left",floor+.12);Footing(left,right,"-threshold",floor);Footing(right,b,"-right",floor+.12);
                    }
                    else Footing(a,b,"",floor+.12);
                }
            }
            var groundFaces=new List<V>();var roofFaces=new List<V>();
            for(int i=0;i<faces.Length;i+=3)
            {
                var tri=new List<V>{outline[faces[i]],outline[faces[i+1]],outline[faces[i+2]]};
                groundFaces.AddRange(new[]{At(tri[0],floor),At(tri[1],floor),At(tri[2],floor),At(tri[2],floor)});
            }
            var roofOutline=RoofOutline(p);var roofVertices=roofOutline.Vertices;var roofTriangles=roofOutline.Triangulate();
            for(int i=0;i<roofTriangles.Length;i+=3)
            {
                var tri=new List<V>{roofVertices[roofTriangles[i]],roofVertices[roofTriangles[i+1]],roofVertices[roofTriangles[i+2]]};
                foreach(bool right in new[]{false,true})
                {var cut=Clip(tri,right);for(int k=1;k+1<cut.Count;k++)roofFaces.AddRange(new[]{At(cut[0],Roof(p,cut[0])),At(cut[k],Roof(p,cut[k])),At(cut[k+1],Roof(p,cut[k+1])),At(cut[k+1],Roof(p,cut[k+1]))});}
            }
            // CPU support already follows this exact entry ramp. Include it
            // in the ordinary worked earth surface/collision as well; mats
            // remain confined to the occupied indoor floor.
            var earthFaces=new List<V>(groundFaces);earthFaces.AddRange(PermanentDwellings.EntranceRamp(p));
            result.Add(new CampComponent{Key="house-earth",Name="Level and compact the house floor and entry ramp",Kind=CampPartKind.Earthwork,Stage=0,Points=earthFaces.ToArray(),Seconds=PermanentDwellings.GroundWorkSeconds(p)});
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
            double partition=-p.DepthM*(p.CivicHall?.33:.13);var intersections=new List<double>();
            for(int i=0;i<outline.Length;i++){var a=outline[i];var b=outline[(i+1)%outline.Length];if((a.Z<=partition&&b.Z>partition)||(b.Z<=partition&&a.Z>partition))intersections.Add(a.X+(b.X-a.X)*(partition-a.Z)/(b.Z-a.Z));}
            intersections.Sort();for(int i=0;i+1<intersections.Count;i+=2){double a=intersections[i],b=intersections[i+1],middle=(a+b)*.5;Panel(new V(a,0,partition),new V(middle-.55,0,partition),floor,eaves-.15,"Room partition");Panel(new V(middle+.55,0,partition),new V(b,0,partition),floor,eaves-.15,"Room partition");Member(new V(middle-.55,floor+1.95,partition),new V(middle+.55,floor+1.95,partition),.11,"Inner doorway lintel");}
            if(p.CivicHall)
            {
                // Two arcades support a high open central hall; the side aisles
                // remain walkable. These are actual finite structural members.
                double arcade=eaves+(p.FlatRoof?-.12:(Peak(p)-Eaves(p))*.42-.12);
                for(double z=-p.DepthM*.5+2;z<p.DepthM*.5-1;z+=3.5)
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        double x=side*p.WidthM*.29;var foot=new V(x,floor,z);var top=new V(x,arcade,z);
                        Member(foot,top,.24,"Hall arcade post",CampPartKind.Post);
                        Member(top-new V(0,1.2,0),new V(x-side*1.2,arcade,z),.17,"Hall knee brace");
                    }
                    Member(new V(-p.WidthM*.29,arcade,z),new V(p.WidthM*.29,arcade,z),.23,"Hall cross beam");
                }
                for(int side=-1;side<=1;side+=2)
                    Member(new V(side*p.WidthM*.29,arcade,-p.DepthM*.5+2),new V(side*p.WidthM*.29,arcade,p.DepthM*.5-1.5),.25,"Arcade plate");
                if(p.RulingHouseHall)
                {
                    // The rear range has two private chambers reached through
                    // the existing central screen passage and an open vestibule.
                    Panel(new V(0,0,-p.DepthM*.5),new V(0,0,-p.DepthM*.385),floor,eaves-.15,"Private council chamber partition");
                    // A low timber dais leaves both side aisles and the rear
                    // passage accessible. Every member is supplied and worked.
                    for(int step=0;step<7;step++)
                    {double z=-4.85+step*.23;Member(new V(-2.25,floor+.12,z),new V(2.25,floor+.12,z),.24,"Audience dais timber");}
                    for(int side=-1;side<=1;side+=2)
                    {
                        double x=side*.36;
                        Member(new V(x,floor+.24,-4.65),new V(x,floor+1.75,-4.65),.12,"High-seat back post",CampPartKind.Post);
                        Member(new V(x,floor+.24,-4.02),new V(x,floor+.77,-4.02),.12,"High-seat front post",CampPartKind.Post);
                        Member(new V(x,floor+.74,-4.65),new V(x,floor+.74,-4.02),.1,"High-seat side rail");
                    }
                    for(int rail=0;rail<4;rail++)
                    {double z=-4.59+rail*.17;Member(new V(-.36,floor+.8,z),new V(.36,floor+.8,z),.12,"High-seat seat timber");}
                    for(int rail=0;rail<3;rail++)
                    {double y=floor+1.05+rail*.27;Member(new V(-.36,y,-4.65),new V(.36,y,-4.65),.1,"High-seat back rail");}
                }
                else Member(new V(-2,floor+.45,-p.DepthM*.25),new V(2,floor+.45,-p.DepthM*.25),.32,"Council bench");
            }
            return result.OrderBy(c=>c.Stage).ToList();
        }
    }
}
