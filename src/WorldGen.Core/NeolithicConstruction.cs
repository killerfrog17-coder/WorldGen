using System;
using System.Collections.Generic;
using System.Linq;

namespace WorldGen.Core
{
    // Local construction consumes portable stocks. No global brick inventory,
    // individual drying jobs or additional simulation clock is introduced.
    public static class NeolithicConstruction
    {
        public const double DrySeconds=172800;
        public static readonly PortableItem[] Items={
            new PortableItem{Kind=PossessionKind.Daub,Name="Clay and straw daub",Form=PortableForm.Clay,Width=.19,Height=.13,Depth=.17,Mass=2.6,Aliases="daub|wall daub"},
            new PortableItem{Kind=PossessionKind.UnfiredMudBrick,Name="Wet mudbrick",Form=PortableForm.Clay,Width=.24,Height=.09,Depth=.13,Mass=2.6,Aliases="wet brick|green brick|unfired mudbrick"},
            new PortableItem{Kind=PossessionKind.DriedMudBrick,Name="Sun-dried mudbrick",Form=PortableForm.Clay,Width=.24,Height=.09,Depth=.13,Mass=2.288,Aliases="mudbrick|dry brick|sun dried brick"}
        };
        public static readonly PortableRecipe[] Recipes={
            new PortableRecipe{Id="mix-daub",Name="Mix clay, straw and water for daub",Output=PossessionKind.Daub,Primary=new[]{PossessionKind.RawClay},Materials=new[]{new CraftMaterialNeed(1,PossessionKind.Straw)},Tools=Array.Empty<CraftCapability>(),WorkSeconds=240,Yield=1,MinMassKg=2,WaterLitres=.2},
            new PortableRecipe{Id="mould-mudbrick",Name="Mould a clay and straw brick",Output=PossessionKind.UnfiredMudBrick,Primary=new[]{PossessionKind.RawClay},Materials=new[]{new CraftMaterialNeed(1,PossessionKind.Straw)},Tools=Array.Empty<CraftCapability>(),WorkSeconds=360,Yield=1,MinMassKg=2,WaterLitres=.2}
        };
        public static bool Green(Possession p)=>p?.Kind==PossessionKind.UnfiredMudBrick;
        public static void Initialise(Possession p)
        {if(p.Kind==PossessionKind.DriedMudBrick){p.Dried=true;p.DryingSeconds=DrySeconds;}}
        public static void Dry(Possession p,double seconds,double rain,double humidity)
        {
            if(!Green(p)||seconds<=0||!double.IsFinite(seconds))return;
            double old=p.DryingSeconds,rate=rain>.1?0:Math.Max(.15,1-D.Clamp(humidity)*.7);
            p.DryingSeconds=Math.Min(DrySeconds,old+seconds*rate);
            p.MassKg=p.MassKg/(1-.12*old/DrySeconds)*(1-.12*p.DryingSeconds/DrySeconds);
            if(p.DryingSeconds>=DrySeconds){p.Kind=PossessionKind.DriedMudBrick;p.Dried=true;}
        }
        public static void CatchUp(Possession p,double solarDays,double rain,double humidity)
        {
            if(!Green(p)||!double.IsFinite(solarDays))return;
            if(p.ProcessClockSet)Dry(p,Math.Max(0,solarDays-p.ProcessSolarDays)*86400,rain,humidity);
            p.ProcessClockSet=true;p.ProcessSolarDays=solarDays;
        }
        public static void ValidateItem(Possession p)
        {
            if((Green(p)||p.Kind==PossessionKind.DriedMudBrick)&&(!double.IsFinite(p.DryingSeconds)||p.DryingSeconds<0||p.DryingSeconds>DrySeconds||p.Kind==PossessionKind.DriedMudBrick&&!p.Dried))throw new ArgumentException("Invalid mudbrick drying state.");
        }
        public static bool WallMaterial(CampWall wall,Possession p)=>p!=null&&(wall==CampWall.Daub?p.Kind==PossessionKind.Daub:wall==CampWall.MudBrick?p.Kind==PossessionKind.DriedMudBrick&&p.Dried:wall==CampWall.Stone&&StoneCrafting.Rock(p));
        public static PossessionKind WallItem(CampWall wall)=>wall==CampWall.Daub?PossessionKind.Daub:wall==CampWall.MudBrick?PossessionKind.DriedMudBrick:PossessionKind.LargeRock;
        public static double WallWidth(CampWall wall)=>wall==CampWall.Daub?.12:wall==CampWall.MudBrick?.28:wall==CampWall.Stone?.34:.035;
        public static double WallKgPerM2(CampWall wall)=>wall==CampWall.Daub?35:wall==CampWall.MudBrick?350:wall==CampWall.Stone?500:0;

        // Axis-aligned local roof opening; every mesh, collision surface and
        // ladder uses this same bounded rectangle, including concave plans.
        public static bool TryHatch(CampBlueprint p,out BuildingFootprint hatch)
        {
            hatch=null;if(p.Footprint==null)return false;
            var entry=PermanentDwellings.Entrance(p);var inward=PermanentDwellings.EntranceOutward(p)*-1;
            var candidates=new List<V>{entry+inward*1.15,new V()};var v=p.Footprint.Vertices;var indices=p.Footprint.Triangulate();
            for(int i=0;i<indices.Length;i+=3)candidates.Add((v[indices[i]]+v[indices[i+1]]+v[indices[i+2]])/3);
            foreach(var c in candidates)
            {
                var h=BuildingFootprint.Rectangle(1.05,1.35).Transformed(c.X,c.Z,0);
                if(!h.Vertices.All(q=>p.Footprint.Contains(q.X,q.Z)))continue;
                var bounds=h.Bounds;bool clear=true;
                for(int i=0;i<v.Length&&clear;i++)
                {
                    V a=v[i],b=v[(i+1)%v.Length];double lo=0,hi=1;
                    bool Slab(double start,double end,double min,double max)
                    {
                        double delta=end-start;if(Math.Abs(delta)<1e-10)return start>=min&&start<=max;
                        double x=(min-start)/delta,y=(max-start)/delta;if(x>y){double swap=x;x=y;y=swap;}lo=Math.Max(lo,x);hi=Math.Min(hi,y);return lo<=hi;
                    }
                    if(Slab(a.X,b.X,bounds.minX-.06,bounds.maxX+.06)&&Slab(a.Z,b.Z,bounds.minZ-.06,bounds.maxZ+.06))clear=false;
                }
                if(clear){hatch=h;return true;}
            }
            return false;
        }
        public static V[] LadderRoute(CampBlueprint p,bool inside)
        {
            if(!p.FlatRoof||!p.RoofEntry||!TryHatch(p,out var hatch))return Array.Empty<V>();
            double roof=PermanentDwellings.Floor(p)+2.2;var bounds=hatch.Bounds;
            if(inside)
            {
                var center=new V((bounds.minX+bounds.maxX)*.5,0,(bounds.minZ+bounds.maxZ)*.5);
                foreach(var direction in new[]{new V(0,0,-1),new V(0,0,1),new V(-1,0,0),new V(1,0,0)})
                {
                    double half=direction.X==0?(bounds.maxZ-bounds.minZ)*.5:(bounds.maxX-bounds.minX)*.5;
                    var insideFoot=center+direction*(half-.3);var insideLanding=center+direction*(half+.48);bool supported=true;
                    foreach(double dx in new[]{-.24,0,.24})foreach(double dz in new[]{-.24,0,.24})
                        if(!p.Footprint.Contains(insideLanding.X+dx,insideLanding.Z+dz))supported=false;
                    if(supported)return new[]{new V(insideFoot.X,PermanentDwellings.Floor(p),insideFoot.Z),new V(insideFoot.X,roof+.06,insideFoot.Z),new V(insideLanding.X,roof+.06,insideLanding.Z)};
                }
                return Array.Empty<V>();
            }
            var e=PermanentDwellings.Entrance(p);var outwards=PermanentDwellings.EntranceOutward(p);var side=new V(outwards.Z,0,-outwards.X);
            var foot=e+side*1.2+outwards*1.15;var top=e+side*1.2+outwards*.36;var landing=e+side*1.2-outwards*.48;
            // Small outlines retain a safe ladder beside the doorway by
            // clamping the landing onto real roof rather than its AABB.
            if(!p.Footprint.Contains(landing.X,landing.Z))return Array.Empty<V>();
            return new[]{new V(foot.X,PermanentDwellings.GroundAt(p,foot.X,foot.Z)+.04,foot.Z),new V(top.X,roof+.06,top.Z),new V(landing.X,roof+.06,landing.Z)};
        }
        static List<V> Clip(List<V> polygon,int axis,double cut,bool greater)
        {
            var output=new List<V>();if(polygon.Count==0)return output;
            double Value(V point)=>axis==0?point.X:point.Z;
            for(int i=0;i<polygon.Count;i++)
            {
                V a=polygon[i],b=polygon[(i+1)%polygon.Count];double av=Value(a)-cut,bv=Value(b)-cut;bool ain=greater?av>=0:av<=0,bin=greater?bv>=0:bv<=0;
                if(ain)output.Add(a);if(ain!=bin)output.Add(a+(b-a)*(av/(av-bv)));
            }
            return output;
        }
        // Four disjoint outside regions partition each original floor triangle;
        // none spans the opening, so a MeshCollider has a real hole as well.
        public static V[] RoofFaces(CampBlueprint p,double y)
        {
            var output=new List<V>();var vertices=p.Footprint.Vertices;var triangles=p.Footprint.Triangulate();
            bool opening=p.RoofEntry&&TryHatch(p,out _);TryHatch(p,out var hatch);var h=hatch?.Bounds??default;
            for(int t=0;t<triangles.Length;t+=3)
            {
                var triangle=new List<V>{vertices[triangles[t]],vertices[triangles[t+1]],vertices[triangles[t+2]]};var pieces=new List<List<V>>();
                if(!opening)pieces.Add(triangle);
                else
                {
                    pieces.Add(Clip(triangle,0,h.minX,false));pieces.Add(Clip(triangle,0,h.maxX,true));
                    var middle=Clip(Clip(triangle,0,h.minX,true),0,h.maxX,false);
                    pieces.Add(Clip(middle,1,h.minZ,false));pieces.Add(Clip(middle,1,h.maxZ,true));
                }
                foreach(var polygon in pieces)for(int i=1;i+1<polygon.Count;i++)
                {
                    V At(V point)=>new V(point.X,y,point.Z);var a=At(polygon[0]);var b=At(polygon[i]);var c=At(polygon[i+1]);
                    if(V.Cross(b-a,c-a).Length<1e-8)continue;if(V.Cross(b-a,c-a).Y<0){var swap=b;b=c;c=swap;}output.AddRange(new[]{a,b,c,c});
                }
            }
            return output.ToArray();
        }
        public static List<CampComponent> Components(CampBlueprint p)
        {
            p.Footprint??=PermanentDwellings.MakeFootprint(p);
            var basis=new CampBlueprint{Version=p.Version,Design=p.Design,Cover=p.Cover,Store=p.Store,ScreenHeightM=p.ScreenHeightM,StoneFootings=p.StoneFootings,WidthM=p.WidthM,DepthM=p.DepthM,FloorHeights=p.FloorHeights,Footprint=p.Footprint,LayoutSeed=p.LayoutSeed,DoorEdge=p.DoorEdge};
            var parts=PermanentDwellings.Components(basis);double floor=PermanentDwellings.Floor(p),roof=floor+2.2;
            foreach(var c in parts.Where(c=>c.Kind==CampPartKind.Wall))
            {
                if(p.FlatRoof)for(int i=0;i<c.Points.Length;i++)if(c.Points[i].Y>floor+1.7)c.Points[i]=new V(c.Points[i].X,roof-.12,c.Points[i].Z);
                if(p.Wall==CampWall.Wattle)continue;
                double area=(c.Points[1]-c.Points[0]).Length*((c.Points[2].Y+c.Points[3].Y-c.Points[0].Y-c.Points[1].Y)*.5);
                c.Name=p.Wall==CampWall.Daub?"Clay-straw daub wall":p.Wall==CampWall.MudBrick?"Sun-dried mudbrick wall":"Rubble-stone wall";c.WidthM=WallWidth(p.Wall);c.Kg=Math.Max(.2,area*WallKgPerM2(p.Wall));c.Seconds=area*(p.Wall==CampWall.Daub?360:900);
            }
            if(p.Wall==CampWall.Daub)
                parts.AddRange(parts.Where(c=>c.Kind==CampPartKind.Wall).Select(c=>new CampComponent{Key=c.Key+"-lattice",Name="Reed lattice beneath daub",Kind=CampPartKind.Reedwork,Stage=1,Points=c.Points,Kg=Math.Max(.2,c.Kg/35*.55),Seconds=c.Seconds*.4}).ToArray());
            if(p.FlatRoof)
            {
                parts.RemoveAll(c=>c.Kind==CampPartKind.Cover||c.Kind==CampPartKind.Rib||c.Kind==CampPartKind.Binding&&c.Points[0].Y>floor+2.4);
                foreach(var c in parts.Where(c=>c.Kind==CampPartKind.Post||c.Kind==CampPartKind.Beam||c.Kind==CampPartKind.Binding))
                {
                    for(int i=0;i<c.Points.Length;i++)if(c.Points[i].Y>floor+1.7)c.Points[i]=new V(c.Points[i].X,roof-.16,c.Points[i].Z);
                    if(c.Points.Length==2)c.LengthM=(c.Points[1]-c.Points[0]).Length;
                    if(c.Kind==CampPartKind.Post||c.Kind==CampPartKind.Beam)c.WidthM=Math.Max(.13,c.WidthM);
                }
                var faces=RoofFaces(p,roof);double area=p.Footprint.Area-(p.RoofEntry&&TryHatch(p,out var hole)?hole.Area:0);
                parts.Add(new CampComponent{Key="house-flat-cover",Name=CampBlueprints.CoverName(p.Cover),Kind=CampPartKind.Cover,Stage=2,Points=faces.Select(v=>new V(v.X,v.Y-.08,v.Z)).ToArray(),Kg=area*CampBlueprints.CoverKg(p.Cover),Seconds=area*90});
                parts.Add(new CampComponent{Key="house-flat-earth",Name="Packed clay-straw roof",Kind=CampPartKind.RoofEarth,Stage=3,Points=faces,Kg=area*65,WidthM=.08,Seconds=area*300});
                int sequence=0;
                void Timber(V a,V b,string name,double width=.14,bool support=true)
                {
                    int n=Math.Max(1,(int)Math.Ceiling((b-a).Length/(support?3:4.2)));
                    for(int j=0;j<n;j++)
                    {
                        var start=a+(b-a)*(j/(double)n);var end=a+(b-a)*((j+1d)/n);
                        parts.Add(new CampComponent{Key="house-flat-timber-"+sequence++,Name=name,Kind=CampPartKind.Beam,Stage=1,Points=new[]{start,end},WidthM=width,LengthM=(end-start).Length,Seconds=240});
                        if(j>0&&support)parts.Add(new CampComponent{Key="house-flat-support-"+sequence++,Name="Roof support post",Kind=CampPartKind.Post,Stage=1,Points=new[]{new V(start.X,floor-.2,start.Z),start},WidthM=.14,LengthM=start.Y-floor+.2,Seconds=360});
                    }
                }
                // Clip real framing spans to the same roof triangles, keeping
                // notches and the hatch open. Heavy primary beams have <=3m
                // unsupported spans and real posts; close joists bridge them.
                List<(double low,double high)> Spans(int axis,double at)
                {
                    var spans=new List<(double low,double high)>();double A(V v)=>axis==0?v.X:v.Z;double B(V v)=>axis==0?v.Z:v.X;
                    for(int i=0;i<faces.Length;i+=4)
                    {
                        var hit=new List<double>();for(int e=0;e<3;e++){V a=faces[i+e],b=faces[i+(e+1)%3];double x=A(a)-at,y=A(b)-at;if(Math.Abs(x)<1e-8)hit.Add(B(a));if(x*y<0)hit.Add(B(a)+(B(b)-B(a))*x/(x-y));}
                        if(hit.Count>1&&hit.Max()-hit.Min()>.02)spans.Add((hit.Min(),hit.Max()));
                    }
                    spans=spans.OrderBy(s=>s.low).ToList();var merged=new List<(double low,double high)>();
                    foreach(var s in spans){if(merged.Count==0||s.low>merged[merged.Count-1].high+1e-7)merged.Add(s);else merged[merged.Count-1]=(merged[merged.Count-1].low,Math.Max(merged[merged.Count-1].high,s.high));}return merged;
                }
                var bounds=p.Footprint.Bounds;int rows=Math.Max(1,(int)Math.Ceiling((bounds.maxZ-bounds.minZ)/2.8));double spacing=(bounds.maxZ-bounds.minZ)/rows;
                for(int row=0;row<=rows;row++){double z=bounds.minZ+row*spacing;foreach(var s in Spans(1,z))Timber(new V(s.low,roof-.16,z),new V(s.high,roof-.16,z),"Primary earth-roof beam");}
                int joists=Math.Max(1,(int)Math.Ceiling((bounds.maxX-bounds.minX)/.65));
                for(int j=0;j<=joists;j++)
                {
                    double x=bounds.minX+(bounds.maxX-bounds.minX)*j/joists;
                    foreach(var s in Spans(0,x))for(int row=0;row<rows;row++){double a=Math.Max(s.low,bounds.minZ+row*spacing),b=Math.Min(s.high,bounds.minZ+(row+1)*spacing);if(b-a>.02)Timber(new V(x,roof-.07,a),new V(x,roof-.07,b),"Closely spaced roof joist",.075,false);}
                }
                if(p.RoofEntry&&TryHatch(p,out var frame))for(int e=0;e<4;e++){var a=frame.Vertices[e];var b=frame.Vertices[(e+1)%4];Timber(new V(a.X,roof-.1,a.Z),new V(b.X,roof-.1,b.Z),"Hatch frame",.12,false);}
                if(p.RoofEntry)foreach(bool inside in new[]{false,true})
                {
                    var path=LadderRoute(p,inside);if(path.Length==0)continue;var a=path[0];var b=path[1];var along=b-a;var stepOff=path[2]-path[1];var side=inside?new V(stepOff.Z,0,-stepOff.X).Unit:V.Cross(along,new V(0,1,0)).Unit;
                    if(side.Length<.1)side=new V(1,0,0);
                    foreach(int s in new[]{-1,1})Timber(a+side*(s*.29),b+side*(s*.29)+new V(0,.65,0),"Ladder rail",.055,false);
                    int rungs=(int)Math.Ceiling(along.Length/.28);for(int r=1;r<=rungs;r++){var at=a+along*(r/(double)rungs);Timber(at-side*.33,at+side*.33,"Ladder rung",.035,false);}
                }
            }
            return parts.OrderBy(c=>c.Stage).ToList();
        }
    }
}
