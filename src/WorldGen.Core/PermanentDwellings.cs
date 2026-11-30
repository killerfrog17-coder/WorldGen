using System;
using System.Collections.Generic;
using System.Linq;

namespace WorldGen.Core
{
    // Local material-backed dwellings, shared by drawn player outlines and
    // generated household plans. A bounds box never defines occupied floor.
    public static class PermanentDwellings
    {
        public static bool Design(CampDesign d)=>d==CampDesign.TimberRoundhouse||d==CampDesign.TimberOvalHouse||d==CampDesign.SunkenHouse||d==CampDesign.FreeformHouse;
        public static BuildingFootprint MakeFootprint(CampBlueprint p)
        {
            double w=p.WidthM,d=p.DepthM;int n=12;var points=new List<V>();
            if(p.Design==CampDesign.FreeformHouse)return BuildingFootprint.RoundedRectangle(w,d,Math.Min(w,d)*.2);
            double irregularity=p.Design==CampDesign.TimberRoundhouse?.035:.055;
            for(int i=0;i<n;i++){double a=(i+.5)*Math.PI*2/n,jitter=1+irregularity*(Rng.Value(p.LayoutSeed,"house-outline",i)-.5);points.Add(new V(Math.Sin(a)*w*.5*jitter,0,Math.Cos(a)*d*.5*jitter));}
            return BuildingFootprint.Polygon(points.ToArray());
        }
        public static double Excavation(CampBlueprint p)=>p.Design==CampDesign.SunkenHouse?.5:0;
        public static double Floor(CampBlueprint p)=>(p.FloorHeights?.Max()??0)+.06-Excavation(p);
        public static double GroundWorkSeconds(CampBlueprint p)
        {
            double area=p.Footprint.Area;
            if(p.BuildingEra>0)
            {
                RampCorners(p,out var a,out var b,out var c,out var d);
                area+=(V.Cross(b-a,c-a).Length+V.Cross(c-a,d-a).Length)*.5;
            }
            return Math.Max(600,area*(Excavation(p)>0?1500:300));
        }
        public static double GroundAt(CampBlueprint p,double x,double z)
        {
            if(p.FloorHeights==null)return 0;
            double u=D.Clamp((x/p.WidthM+.5)*2,0,2),v=D.Clamp((z/p.DepthM+.5)*2,0,2);int a=Math.Min(1,(int)u),b=Math.Min(1,(int)v);u-=a;v-=b;
            return(p.FloorHeights[a*3+b]*(1-u)+p.FloorHeights[(a+1)*3+b]*u)*(1-v)+(p.FloorHeights[a*3+b+1]*(1-u)+p.FloorHeights[(a+1)*3+b+1]*u)*v;
        }
        public static int EntranceEdge(CampBlueprint p)
        {
            var v=p.Footprint.Vertices;if(p.DoorEdge>=0&&p.DoorEdge<v.Length)return p.DoorEdge;
            int edge=0;double best=double.NegativeInfinity;
            for(int i=0;i<v.Length;i++){var at=(v[i]+v[(i+1)%v.Length])*.5;double score=at.Z-Math.Abs(at.X)*.35;if(score>best){best=score;edge=i;}}return edge;
        }
        public static V Entrance(CampBlueprint p){var v=p.Footprint.Vertices;int e=EntranceEdge(p);var a=(v[e]+v[(e+1)%v.Length])*.5;return new V(a.X,Floor(p),a.Z);}
        public static V EntranceOutward(CampBlueprint p)
        {
            var vertices=p.Footprint.Vertices;int e=EntranceEdge(p);var along=(vertices[(e+1)%vertices.Length]-vertices[e]).Unit;var middle=Entrance(p);
            var outward=new V(along.Z,0,-along.X);return p.Footprint.Contains(middle.X+outward.X*.05,middle.Z+outward.Z*.05)?outward*-1:outward;
        }
        static void RampCorners(CampBlueprint p,out V a,out V b,out V c,out V d)
        {
            var vertices=p.Footprint.Vertices;int e=EntranceEdge(p);var first=vertices[e];var last=vertices[(e+1)%vertices.Length];var along=(last-first).Unit;var middle=(first+last)*.5;
            var outward=EntranceOutward(p);
            double half=Math.Min(1.05,(last-first).Length*.8)*.5;var inner=middle-outward*(p.BuildingEra>0?0:.12);var outer=middle+outward*1.8;
            V At(V v,int end)=>new V(v.X,end<0?Floor(p):p.EntranceGroundHeights!=null?p.EntranceGroundHeights[end]:GroundAt(p,v.X,v.Z)+.02,v.Z);
            a=At(inner-along*half,-1);b=At(outer-along*half,0);c=At(outer+along*half,1);d=At(inner+along*half,-1);
        }
        public static (V Left,V Right) EntranceRampOuter(CampBlueprint p)
        {RampCorners(p,out _,out var left,out var right,out _);return(left,right);}
        public static V[] EntranceRamp(CampBlueprint p)
        {
            RampCorners(p,out var a,out var b,out var c,out var d);var ramp=new[]{a,b,c,d};
            if(V.Cross(ramp[1]-ramp[0],ramp[2]-ramp[0]).Y<0)Array.Reverse(ramp);return ramp;
        }
        public static double Roof(CampBlueprint p,V at)
        {
            if(p.BuildingEra>0)return LaterDwellings.Roof(p,at);
            if(p.FlatRoof)return Floor(p)+2.2;
            if(p.Design==CampDesign.FreeformHouse)return Floor(p)+1.85+1.25*Math.Max(0,1-Math.Abs(at.X)/(p.WidthM*.5));
            double length=Math.Sqrt(at.X*at.X+at.Z*at.Z);if(length<1e-8)return Floor(p)+3.1;
            double dx=at.X/length,dz=at.Z/length,boundary=double.PositiveInfinity;var vertices=p.Footprint.Vertices;
            for(int i=0;i<vertices.Length;i++)
            {
                var a=vertices[i];var edge=vertices[(i+1)%vertices.Length]-a;double cross=dx*edge.Z-dz*edge.X;if(Math.Abs(cross)<1e-10)continue;
                double ray=(a.X*edge.Z-a.Z*edge.X)/cross,along=(a.X*dz-a.Z*dx)/cross;
                if(ray>0&&along>=-1e-8&&along<=1+1e-8)boundary=Math.Min(boundary,ray);
            }
            return Floor(p)+1.85+1.25*Math.Max(0,1-length/boundary);
        }
        public static bool GroundPrepared(CampBlueprint p)
        {double required=GroundWorkSeconds(p);foreach(var part in p.Parts)if(part.Key=="house-earth"&&part.WorkSeconds+1e-6>=required)return true;return false;}
        public static Possession SaplingPole(ScatterInstance tree,CampComponent part)
        {
            if(tree.Kind!=ScatterKind.GeneratedTree||part.Kg>0||part.WidthM<=0||tree.HeightM<part.LengthM+.2||tree.HeightM>9)return null;
            var wood=new TreeMorphology(tree.Variant);if(wood.Form!=TreeGrowthForm.BroadCrown&&wood.Form!=TreeGrowthForm.NeedleCrown)return null;
            double diameter=part.WidthM*1.1,length=part.LengthM+.02;
            if(tree.WidthM*wood.TrunkRadius*2<diameter)return null;
            return new Possession{Id="sapling-pole-"+tree.Id.ToString("x16"),NaturalId=tree.Id,Kind=PossessionKind.TrimmedPole,Position=tree.Position,Place=PossessionPlace.Ground,
                WidthM=diameter,DepthM=diameter,HeightM=length,MassKg=Math.PI*diameter*diameter*.25*length*wood.WoodDensityKgM3,
                WoodSoundness=.9,WoodStraightness=.85,Variant=tree.Variant,Tint=wood.Heartwood,CellsWide=Math.Max(1,(int)Math.Ceiling(diameter/.1)),CellsHigh=Math.Max(1,(int)Math.Ceiling(length/.1))};
        }
        public static List<CampComponent> Components(CampBlueprint p)
        {
            if(p.BuildingEra>0)return LaterDwellings.Components(p);
            if(p.Wall!=CampWall.Wattle||p.FlatRoof||p.RoofEntry)return NeolithicConstruction.Components(p);
            p.Footprint??=MakeFootprint(p);p.Footprint.Validate();var vertices=p.Footprint.Vertices;var triangles=p.Footprint.Triangulate();var result=new List<CampComponent>();int sequence=0;double floor=Floor(p),eaves=floor+1.85;
            V At(V a,double y)=>new V(a.X,y,a.Z);
            void Member(V a,V b,double width,CampPartKind kind)
                =>result.Add(new CampComponent{Key="house-wood-"+sequence++,Name=kind==CampPartKind.Post?"Timber post":"Roof timber",Kind=kind,Stage=1,Points=new[]{a,b},LengthM=(b-a).Length,WidthM=width,Seconds=kind==CampPartKind.Post?360:240});
            void Wood(V a,V b,double width,CampPartKind kind=CampPartKind.Beam)
            {
                int sections=Math.Max(1,(int)Math.Ceiling((b-a).Length/4.2));
                for(int k=0;k<sections;k++)
                {
                    var start=a+(b-a)*(k/(double)sections);var end=a+(b-a)*((k+1d)/sections);Member(start,end,width,kind);
                    if(k>0&&kind!=CampPartKind.Post)Member(new V(start.X,GroundAt(p,start.X,start.Z)-.25,start.Z),start,.075,CampPartKind.Post);
                }
            }
            void Bind(V at)=>result.Add(new CampComponent{Key="house-tie-"+sequence++,Name="Structural binding",Kind=CampPartKind.Binding,Stage=2,Points=new[]{at},Kg=.045,Seconds=120});
            void Wall(V a,V b,double low,double high)
            {
                if((b-a).Length<.02||high-low<.02)return;
                if(p.Design==CampDesign.FreeformHouse&&a.X*b.X<-.000001){var ridge=a+(b-a)*(-a.X/(b.X-a.X));Wall(a,ridge,low,high);Wall(ridge,b,low,high);return;}
                double topA=p.Design==CampDesign.FreeformHouse?Roof(p,a):high,topB=p.Design==CampDesign.FreeformHouse?Roof(p,b):high;
                double area=(b-a).Length*((topA+topB)*.5-low);result.Add(new CampComponent{Key="house-wall-"+sequence++,Name="Woven wall panel",Kind=CampPartKind.Wall,Stage=2,Points=new[]{At(a,low),At(b,low),At(b,topB),At(a,topA)},Kg=Math.Max(.2,area*CampBlueprints.CoverKg(p.Cover)*1.1),Seconds=180+area*90});
            }
            var floors=new List<V>();for(int i=0;i<triangles.Length;i+=3){V a=vertices[triangles[i]],b=vertices[triangles[i+1]],c=vertices[triangles[i+2]];floors.AddRange(new[]{At(a,floor),At(b,floor),At(c,floor),At(c,floor)});}
            int door=EntranceEdge(p);
            var earth=new List<V>(floors);
            // Packed banks and a ramp also support a raised, level floor on
            // sloping ground; only sunken floors require a terrain opening.
            if(Design(p.Design))
            {
                earth.AddRange(EntranceRamp(p));
                void Bank(V a,V b)=>earth.AddRange(new[]{At(a,floor-.03),At(b,floor-.03),At(b,GroundAt(p,b.X,b.Z)+.04),At(a,GroundAt(p,a.X,a.Z)+.04)});
                for(int i=0;i<vertices.Length;i++)
                {
                    var a=vertices[i];var b=vertices[(i+1)%vertices.Length];if(i!=door){Bank(a,b);continue;}
                    double half=Math.Min(1.05,(b-a).Length*.8)/(2*(b-a).Length);Bank(a,a+(b-a)*(.5-half));Bank(a+(b-a)*(.5+half),b);
                }
                var ramp=EntranceRamp(p);for(int i=0;i<4;i++){var a=ramp[i];var b=ramp[(i+1)%4];if(Math.Abs(a.Y-floor)<.001&&Math.Abs(b.Y-floor)<.001)continue;earth.AddRange(new[]{a,b,new V(b.X,GroundAt(p,b.X,b.Z)+.04,b.Z),new V(a.X,GroundAt(p,a.X,a.Z)+.04,a.Z)});}
            }
            result.Add(new CampComponent{Key="house-earth",Name=Excavation(p)>0?"Excavate and prepare the floor and entry ramp":"Level and pack the floor",Kind=CampPartKind.Earthwork,Stage=0,Points=earth.ToArray(),Kg=0,Seconds=Math.Max(600,p.Footprint.Area*(Excavation(p)>0?1500:300))});
            for(int i=0;i<vertices.Length;i++)
            {
                var a=vertices[i];var b=vertices[(i+1)%vertices.Length];double length=(b-a).Length;int bays=Math.Max(1,(int)Math.Ceiling(length/1.35));
                for(int j=0;j<bays;j++)
                {
                    V x=a+(b-a)*(j/(double)bays),z=a+(b-a)*((j+1d)/bays);
                    double opening=Math.Min(1.05,length*.8),lo=.5-opening/(2*length),hi=.5+opening/(2*length),left=j/(double)bays,right=(j+1d)/bays;
                    double top=p.Design==CampDesign.FreeformHouse?Roof(p,x):eaves;
                    if(i!=door||left<lo||left>hi){Wood(At(x,GroundAt(p,x.X,x.Z)-.32),At(x,top+.08),.075,CampPartKind.Post);Bind(At(x,top));}Wood(At(x,eaves),At(z,eaves),.065);
                    if(i!=door){Wall(x,z,floor,eaves);continue;}
                    if(left<lo)Wall(x,a+(b-a)*Math.Min(right,lo),floor,eaves);
                    if(right>hi)Wall(a+(b-a)*Math.Max(left,hi),z,floor,eaves);
                    double start=Math.Max(left,lo),end=Math.Min(right,hi);if(end>start)Wall(a+(b-a)*start,a+(b-a)*end,floor+1.68,eaves);
                }
                if(i==door)foreach(double t in new[]{.5-Math.Min(1.05,length*.8)/(2*length),.5+Math.Min(1.05,length*.8)/(2*length)}){var jamb=a+(b-a)*t;double top=p.Design==CampDesign.FreeformHouse?Roof(p,jamb):eaves;Wood(At(jamb,GroundAt(p,jamb.X,jamb.Z)-.32),At(jamb,top+.08),.075,CampPartKind.Post);Bind(At(jamb,top));}
            }
            // Generated round/oval houses have one coherent crown and radial
            // rafters. Concave drawn plans retain their genuinely empty notches.
            bool radial=p.Design!=CampDesign.FreeformHouse;var roofVertices=radial?vertices.Concat(new[]{new V()}).ToArray():vertices;
            var roofTriangles=radial?Enumerable.Range(0,vertices.Length).SelectMany(i=>new[]{i,(i+1)%vertices.Length,vertices.Length}).ToArray():triangles;
            for(int i=0;i<roofTriangles.Length;i+=3)
            {
                V a=roofVertices[roofTriangles[i]],b=roofVertices[roofTriangles[i+1]],c=roofVertices[roofTriangles[i+2]];var points=new List<V>();double area=0;
                void Face(V x,V y,V z,int depth)
                {
                    if(depth>0){var xy=(x+y)*.5;var yz=(y+z)*.5;var zx=(z+x)*.5;Face(x,xy,zx,depth-1);Face(xy,y,yz,depth-1);Face(zx,yz,z,depth-1);Face(xy,yz,zx,depth-1);return;}
                    var xx=At(x,Roof(p,x));var yy=At(y,Roof(p,y));var zz=At(z,Roof(p,z));area+=V.Cross(yy-xx,zz-xx).Length*.5;points.AddRange(new[]{xx,yy,zz,zz});
                }
                if(radial)Face(a,b,c,0);
                else foreach(int side in new[]{-1,1})
                {
                    // Clip each original polygon triangle at the ridge. Every
                    // resulting roof face lies in exactly one plane.
                    var clipped=new List<V>();var original=new[]{a,b,c};
                    for(int edge=0;edge<3;edge++)
                    {
                        var from=original[edge];var to=original[(edge+1)%3];bool inside=from.X*side>=0,next=to.X*side>=0;
                        if(inside)clipped.Add(from);if(inside!=next)clipped.Add(from+(to-from)*(-from.X/(to.X-from.X)));
                    }
                    for(int face=1;face+1<clipped.Count;face++)Face(clipped[0],clipped[face],clipped[face+1],0);
                    for(int edge=0;edge<clipped.Count;edge++){var from=clipped[edge];var to=clipped[(edge+1)%clipped.Count];if((to-from).Length>.02)Wood(At(from,Roof(p,from)-.045),At(to,Roof(p,to)-.045),.045,CampPartKind.Rib);}
                }
                result.Add(new CampComponent{Key="house-roof-"+i,Name=CampBlueprints.CoverName(p.Cover),Kind=CampPartKind.Cover,Stage=3,Points=points.ToArray(),Kg=Math.Max(.25,area*CampBlueprints.CoverKg(p.Cover)*1.2),Seconds=Math.Max(120,area*120)});
                if(radial)Wood(At(a,eaves),At(c,Roof(p,c)-.04),.045,CampPartKind.Rib);
            }
            if(radial)Bind(new V(0,Floor(p)+3.05,0));
            result.Add(new CampComponent{Key="house-floor",Name="Floor mats and bedding",Kind=CampPartKind.Floor,Stage=3,Points=floors.Select(v=>new V(v.X,v.Y+.018,v.Z)).ToArray(),Kg=Math.Max(.5,p.Footprint.Area*.35),Seconds=Math.Max(180,p.Footprint.Area*45)});
            if(p.StoneFootings)
            {
                // Additive support: retrofitting cannot rename, resize or
                // invalidate any already supplied timber, wall or roof part.
                const double height=.4,width=.22;
                void Stones(V a,V b,int edge,int section)
                {
                    double length=(b-a).Length;if(length<.02)return;int pieces=Math.Max(1,(int)Math.Ceiling(length/.9));
                    for(int k=0;k<pieces;k++)
                    {
                        V start=a+(b-a)*(k/(double)pieces),end=a+(b-a)*((k+1d)/pieces);double mass=(end-start).Length*height*width*1500;
                        result.Add(new CampComponent{Key="house-stone-footing-"+edge+"-"+section+"-"+k,Name="Low rubble-stone footing",Kind=CampPartKind.Stonework,Stage=0,
                            Points=new[]{At(start,floor),At(end,floor)},LengthM=height,WidthM=width,Kg=mass,Seconds=180+mass*3});
                    }
                }
                for(int i=0;i<vertices.Length;i++)
                {
                    var a=vertices[i];var b=vertices[(i+1)%vertices.Length];
                    if(i!=door){Stones(a,b,i,0);continue;}
                    double half=Math.Min(1.05,(b-a).Length*.8)/(2*(b-a).Length);
                    Stones(a,a+(b-a)*(.5-half),i,0);Stones(a+(b-a)*(.5+half),b,i,1);
                }
            }
            return result.OrderBy(c=>c.Stage).ToList();
        }
    }
}
