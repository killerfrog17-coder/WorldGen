using System;
using System.Collections.Generic;
using System.Linq;
namespace WorldGen.Core
{
    // Append only: existing saves store the numeric design and component keys.
    public enum CampDesign { LeanTo,Windbreak,DryingRack,MaterialStore,BrushHut,ConicalTent,RidgeTent,LongHut,OpenCanopy,BoneLodge,StoneShelter,RaisedBed,HideFrame,RaisedCache,StoneWindbreak,ReedRaft,SkinBoat,TimberRoundhouse,TimberOvalHouse,SunkenHouse,FreeformHouse,DugoutCanoe,FishWeir,LivestockPen }
    public enum CampCover { Brush,Hide,Bark,Reed }
    public enum CampWall { Wattle,Daub,MudBrick,Stone }
    public enum CampStore { Wood,Stone,Vegetation }
    public enum CampPartKind { Post,Beam,Rib,Binding,Cover,Stonework,Bonework,Deck,Reedwork,Seal,Earthwork,Wall,Floor,Hull,RoofEarth,Door }
    [Serializable] public sealed class CampPartState
    {
        public string Key=""; public double WorkSeconds;
        [System.Runtime.Serialization.OptionalField] public double Weathering;
        public List<Possession> Materials=new List<Possession>();
        public CampPartState Copy()=>new CampPartState{Key=Key,WorkSeconds=WorkSeconds,Weathering=Weathering,Materials=Materials.Select(p=>p.Copy()).ToList()};
    }
    [Serializable] public sealed class CampBlueprint
    {
        public int Version=1,Revision;public CampDesign Design;public CampCover Cover;public CampStore Store;
        [System.Runtime.Serialization.OptionalField] public double ScreenHeightM;
        [System.Runtime.Serialization.OptionalField] public bool StoneFootings;
        public CampWall Wall;public bool FlatRoof,RoofEntry,GateOpen;public int BuildingEra;
        public bool CivicHall,RulingHouseHall;
        public double WidthM=2,DepthM=2;public List<CampPartState> Parts=new List<CampPartState>();
        [System.Runtime.Serialization.OptionalField] public double[] FloorHeights;
        public double[] EntranceGroundHeights;
        public BuildingFootprint Footprint;public int LayoutSeed,DoorEdge=-1;
        public CampBlueprint Copy(){var p=(CampBlueprint)MemberwiseClone();p.Parts=Parts.Select(s=>s.Copy()).ToList();p.FloorHeights=FloorHeights==null?null:(double[])FloorHeights.Clone();p.EntranceGroundHeights=EntranceGroundHeights==null?null:(double[])EntranceGroundHeights.Clone();p.Footprint=Footprint?.Copy();return p;}
    }
    public sealed class CampComponent
    {
        public string Key,Name;public CampPartKind Kind;public int Stage;public V[] Points;
        public double LengthM,WidthM,Kg,Seconds;
    }
    public readonly struct CampProtection
    {
        public readonly double Rain,Wind,Shade;
        public CampProtection(double rain,double wind,double shade){Rain=rain;Wind=wind;Shade=shade;}
    }
    public static partial class CampBlueprints
    {
        public static string Name(CampDesign d)=>Definition(d).Name;
        public static string Name(CampBlueprint p)=>p.RulingHouseHall?"Ruling-house audience hall":p.CivicHall?"Public assembly hall":Name(p.Design);
        public static (double minW,double maxW,double minD,double maxD) Limits(CampDesign d)=>Definition(d).Limits;
        public static CampBlueprint Create(CampDesign d,double width,double depth,CampCover cover=CampCover.Brush,CampStore store=CampStore.Wood,int layoutSeed=0)
        {
            var l=Limits(d);double grid=d==CampDesign.DugoutCanoe?20:4;double Snap(double x)=>Math.Round(x*grid)/grid;
            width=Math.Max(l.minW,Math.Min(l.maxW,Snap(width)));depth=Math.Max(l.minD,Math.Min(l.maxD,Snap(depth)));
            var plan=new CampBlueprint{Version=2,Design=d,WidthM=width,DepthM=Round(d)?width:depth,Cover=d==CampDesign.SkinBoat?CampCover.Hide:d==CampDesign.ReedRaft?CampCover.Reed:cover,Store=store,LayoutSeed=layoutSeed};
            if(PermanentDwellings.Design(d))plan.Footprint=PermanentDwellings.MakeFootprint(plan);return plan;
        }
        public static double Height(CampBlueprint p)=>PermanentDwellings.Design(p.Design)?PermanentDwellings.Floor(p)+(p.BuildingEra>0?(p.FlatRoof?LaterDwellings.Eaves(p):LaterDwellings.Peak(p)):(p.FlatRoof?2.2:3.1)):NominalHeight(p)+Math.Max(0,p.FloorHeights?.Max()??0);
        public static double FloorAt(CampBlueprint p,double x,double z)
        {
            if(PermanentDwellings.Design(p.Design))return PermanentDwellings.Floor(p);
            if(p.FloorHeights==null)return 0;double u=Math.Max(0,Math.Min(2,(x/p.WidthM+.5)*2)),v=Math.Max(0,Math.Min(2,(z/p.DepthM+.5)*2));int a=Math.Min(1,(int)u),b=Math.Min(1,(int)v);u-=a;v-=b;
            var f=p.FloorHeights;return (f[a*3+b]*(1-u)+f[(a+1)*3+b]*u)*(1-v)+(f[a*3+b+1]*(1-u)+f[(a+1)*3+b+1]*u)*v;
        }
        public static List<CampComponent> Components(CampBlueprint p)
        {
            if(PermanentDwellings.Design(p.Design))return PermanentDwellings.Components(p);
            if(p.Design==CampDesign.FishWeir)return MesolithicWaterworks.WeirComponents(p);
            if(p.Design==CampDesign.LivestockPen)return LivestockPens.Components(p);
            if(PrimitiveWatercraft.Design(p.Design))return PrimitiveWatercraft.Components(p);
            if((int)p.Design>(int)CampDesign.BrushHut)return ShelterComponents(p);
            var list=new List<CampComponent>();double w=p.WidthM,d=p.DepthM,h=Height(p),front=.35+Math.Max(0,p.FloorHeights?.Max()??0);int sequence=0;
            void Wood(CampPartKind kind,V[] points,double width,int stage=1)
            {
                double length=0;for(int i=1;i<points.Length;i++)length+=(points[i]-points[i-1]).Length;
                list.Add(new CampComponent{Key="p"+sequence++,Name=kind==CampPartKind.Post?"Support":kind==CampPartKind.Rib?"Roof rib":"Crosspiece",Kind=kind,Stage=stage,Points=points,LengthM=length+(kind==CampPartKind.Post?.12:0),WidthM=width,Kg=0,Seconds=kind==CampPartKind.Post?120:90});
            }
            void Bar(V a,V b,double width=.025,CampPartKind kind=CampPartKind.Beam,int stage=1){if(kind==CampPartKind.Post)a=new V(a.X,FloorAt(p,a.X,a.Z)-.1,a.Z);Wood(kind,new[]{a,b},width,stage);}
            void Bind(V at)=>list.Add(new CampComponent{Key="p"+sequence++,Name="Lashing",Kind=CampPartKind.Binding,Stage=2,Points=new[]{at},Kg=.02,Seconds=90});
            void Panel(V a,V b,V c,V e)
            {
                double area=V.Cross(b-a,e-a).Length;
                list.Add(new CampComponent{Key="p"+sequence++,Name=CoverName(p.Cover),Kind=CampPartKind.Cover,Stage=3,Points=new[]{a,b,c,e},Kg=Math.Max(.15,area*CoverKg(p.Cover)),Seconds=120});
            }
            if(p.Design==CampDesign.BrushHut)
            {
                int n=(int)Math.Ceiling(w*2.5);if(n%2!=0)n++;
                for(int i=0;i<n;i++)
                {
                    double a=(i-1)*Math.PI*2/n;var path=new V[7];
                    for(int j=0;j<7;j++){double t=j/6d*Math.PI/2;double x=Math.Sin(a)*w*.5*Math.Cos(t),z=Math.Cos(a)*w*.5*Math.Cos(t);path[j]=new V(x,h*Math.Sin(t)+FloorAt(p,x,z)*(1-Math.Sin(t)),z);}
                    if(i!=1){Wood(CampPartKind.Rib,path,.018,0);Bind(path[5]);}
                    // Two lower sectors form a usable doorway, with the roof
                    // continuing overhead and no rib across the entrance.
                    {
                        double b=i*Math.PI*2/n;
                        for(int j=0;j<3;j++)
                        {
                            if(i<2&&j<2)continue;
                            V P(double angle,double t){double x=Math.Sin(angle)*w*.5*Math.Cos(t),z=Math.Cos(angle)*w*.5*Math.Cos(t);return new V(x,h*Math.Sin(t)+FloorAt(p,x,z)*(1-Math.Sin(t)),z);}
                            double lo=j*Math.PI/6,hi=(j+1)*Math.PI/6;
                            Panel(P(a,lo),P(b,lo),P(b,hi),P(a,hi));
                        }
                    }
                }
                // A deliberately open entrance between ribs 0 and 1.
            }
            else if(p.Design==CampDesign.LeanTo)
            {
                int bays=(int)Math.Ceiling(w/1.7);
                for(int i=0;i<=bays;i++)
                {
                    double x=-w*.5+w*i/bays;Bar(new V(x,-.1,-d*.5),new V(x,h,-d*.5),.035,CampPartKind.Post,0);Bar(new V(x,-.1,d*.5),new V(x,front,d*.5),.025,CampPartKind.Post,0);
                    Bind(new V(x,h,-d*.5));Bind(new V(x,front,d*.5));
                }
                for(int i=0;i<bays;i++)
                {double a=-w*.5+w*i/bays,b=-w*.5+w*(i+1)/bays;Bar(new V(a,h,-d*.5),new V(b,h,-d*.5),.035);Bar(new V(a,front,d*.5),new V(b,front,d*.5));}
                int ribs=(int)Math.Ceiling(w/.45);
                for(int i=0;i<=ribs;i++){double x=-w*.5+w*i/ribs;Bar(new V(x,h,-d*.5),new V(x,front,d*.5),.018,CampPartKind.Rib);if(i<ribs){double b=-w*.5+w*(i+1)/ribs;Panel(new V(x,h,-d*.5),new V(b,h,-d*.5),new V(b,front,d*.5),new V(x,front,d*.5));}}
            }
            else if(p.Design==CampDesign.DryingRack&&p.Version>=2)
            {
                for(int side=-1;side<=1;side+=2){double x=side*w*.5;
                    Bar(new V(x,FloorAt(p,x,-d*.5)-.1,-d*.5),new V(x,h+.18,d*.18),.035,CampPartKind.Post,0);
                    Bar(new V(x,FloorAt(p,x,d*.5)-.1,d*.5),new V(x,h+.18,-d*.18),.035,CampPartKind.Post,0);Bind(new V(x,h,0));}
                Bar(new V(-w*.5-.12,h,0),new V(w*.5+.12,h,0),.035);
            }
            else
            {
                int bays=(int)Math.Ceiling(w/1.4);bool screen=p.Design==CampDesign.Windbreak;
                for(int i=0;i<=bays;i++)for(int side=0;side<(screen?1:2);side++)
                {double x=-w*.5+w*i/bays,z=screen?0:(side==0?-d*.5:d*.5);Bar(new V(x,-.1,z),new V(x,h,z),.03,CampPartKind.Post,0);Bind(new V(x,h,z));}
                for(int i=0;i<bays;i++)
                {
                    double a=-w*.5+w*i/bays,b=-w*.5+w*(i+1)/bays;
                    for(int side=0;side<(screen?1:2);side++){double z=screen?0:(side==0?-d*.5:d*.5);Bar(new V(a,h,z),new V(b,h,z));if(p.Design==CampDesign.MaterialStore)Bar(new V(a,.2,z),new V(b,.2,z));}
                    if(screen)Panel(new V(a,FloorAt(p,a,0),0),new V(b,FloorAt(p,b,0),0),new V(b,h,0),new V(a,h,0));
                }
                if(!screen)for(int i=0;i<=bays;i++){double x=-w*.5+w*i/bays;Bar(new V(x,h,-d*.5),new V(x,h,d*.5));}
            }
            return list.OrderBy(c=>c.Stage).ToList();
        }
        public static CampPartState State(CampBlueprint p,CampComponent c)
        {foreach(var state in p.Parts)if(state.Key==c.Key)return state;return null;}
        static double MaterialMass(CampPartState state)
        {double mass=0;if(state!=null)foreach(var item in state.Materials)mass+=item.MassKg;return mass;}
        public static double Supplied(CampBlueprint p,CampComponent c)=>MaterialMass(State(p,c));
        public static bool HasMaterial(CampBlueprint p,CampComponent c)=>c.Kind==CampPartKind.Earthwork|| (c.Kg>0?Supplied(p,c)+1e-8>=c.Kg:State(p,c)?.Materials.Count==1);
        public static bool Done(CampBlueprint p,CampComponent c)
        {var state=State(p,c);return HasMaterial(p,c)&&(state?.WorkSeconds??0)+1e-8>=c.Seconds;}
        public static bool Complete(CampBlueprint p)
        {foreach(var part in QueryComponents(p))if(!Done(p,part))return false;return true;}
        public static int Stage(CampBlueprint p)
        {int stage=int.MaxValue;foreach(var part in QueryComponents(p))if(!Done(p,part))stage=Math.Min(stage,part.Stage);return stage==int.MaxValue?4:stage;}
        public static bool CoverMaterial(CampBlueprint p,Possession item)=>item!=null&&(p.Cover==CampCover.Hide?CampRules.Hide(item):p.Cover==CampCover.Bark?item.Kind==PossessionKind.BarkSheet:p.Cover==CampCover.Reed?item.Kind==PossessionKind.ReedBundle||item.Kind==PossessionKind.WovenMat:item.Kind==PossessionKind.DryGrass||item.Kind==PossessionKind.LeafLitter||item.Kind==PossessionKind.ReedBundle||item.Kind==PossessionKind.WovenMat);
        public static bool Suitable(CampBlueprint p,CampComponent c,Possession item)
        {
            if(item==null||item.MassKg<=0||item.UseDamage>=.8)return false;
            if(c.Kind==CampPartKind.Earthwork)return false;
            if(c.Kind==CampPartKind.Door)return item.Kind==PossessionKind.WoodBoard;
            if(p.BuildingEra>0&&c.Key.StartsWith("later-footing-",StringComparison.Ordinal))return StoneCrafting.Rock(item);
            if(c.Kind==CampPartKind.Hull)return MesolithicWaterworks.SuitableHull(p,c,item);
            if(c.Kind==CampPartKind.Floor)return item.Kind==PossessionKind.WovenMat||item.Kind==PossessionKind.ReedBundle||item.Kind==PossessionKind.DryGrass;
            if(c.Kind==CampPartKind.Wall)return p.Wall==CampWall.Wattle?CoverMaterial(p,item):NeolithicConstruction.WallMaterial(p.Wall,item);
            if(c.Kind==CampPartKind.RoofEarth)return item.Kind==PossessionKind.Daub;
            if(PrimitiveWatercraft.Design(p.Design)&&c.Kind==CampPartKind.Cover)return CampRules.Hide(item);
            if(c.Kind==CampPartKind.Reedwork)return item.Kind==PossessionKind.ReedBundle;
            if(c.Kind==CampPartKind.Seal)return item.Kind==PossessionKind.CompoundAdhesive;
            if(c.Kind==CampPartKind.Binding)return FrameRules.Binding(item);
            if(c.Kind==CampPartKind.Cover)return CoverMaterial(p,item);
            if(c.Kind==CampPartKind.Stonework)return StoneCrafting.Rock(item);
            if(c.Kind==CampPartKind.Bonework)return item.Kind==PossessionKind.Bone||item.Kind==PossessionKind.Antler;
            if((c.Kind==CampPartKind.Post||c.Kind==CampPartKind.Beam)&&item.Kind==PossessionKind.Bone)return item.HeightM+.035>=c.LengthM&&item.WidthM>=c.WidthM&&item.UseDamage<.8;
            if(c.Kind==CampPartKind.Deck)return (item.Kind==PossessionKind.Branch||item.Kind==PossessionKind.TrimmedPole)&&item.HeightM>=.25&&item.WidthM>=.012&&item.UseDamage<.8&&item.WoodSoundness>=.45;
            return (item.Kind==PossessionKind.Branch||item.Kind==PossessionKind.TrimmedPole)&&item.UseDamage<.8&&item.WoodSoundness>=.45&&item.HeightM+.035>=c.LengthM&&item.WidthM>=c.WidthM&&item.WidthM<=Math.Max(.085,c.WidthM*2.8)&&
                (p.Design!=CampDesign.BrushHut||item.Kind==PossessionKind.Branch&&item.WidthM<=.04);
        }
        public static string Requirement(CampComponent c)=>c.Kind==CampPartKind.Earthwork?c.Name+" · prepare the ground":c.Kg>0?c.Name+" · "+c.Kg.ToString("0.00")+" kg":c.Name+" · wood ≥"+c.LengthM.ToString("0.00")+" m × "+(c.WidthM*100).ToString("0.0")+" cm";
        public static bool Supply(CampBlueprint p,string key,PlayerInventory inventory,string itemId,bool canCut,out Possession offcut,out string reason)
        {
            offcut=null;reason="";var c=Components(p).FirstOrDefault(c=>c.Key==key);var source=inventory.Find(itemId);
            if(c==null||c.Stage!=Stage(p)||HasMaterial(p,c)||!Suitable(p,c,source)){reason="Material does not fit the current component.";return false;}
            if(inventory.Crafts.Any(j=>PortableCrafting.Affects(j,itemId))){reason="This material is being worked.";return false;}
            if(c.Kg==0&&source.HeightM>c.LengthM+.1&&!canCut){reason="A cutting tool is needed to shorten this wood.";return false;}
            var s=State(p,c);if(s==null){s=new CampPartState{Key=key};p.Parts.Add(s);}
            var piece=source.Copy();piece.Place=PossessionPlace.Ground;piece.ContainerId="";piece.CampOwner=null;piece.BoundContainerId=null;piece.GroundMoving=piece.InFlight=false;
            if(c.Kg>0)
            {
                double take=Math.Min(source.MassKg,Math.Max(0,c.Kg-Supplied(p,c)));
                piece.MassKg=take;piece.NaturalId=0;
                if(take>=source.MassKg-1e-8)inventory.Items.Remove(source);
                else{source.MassKg-=take;piece.Id="build-"+Guid.NewGuid().ToString("N");}
            }
            else
            {
                inventory.Items.Remove(source);
                if(source.HeightM>c.LengthM+.1)
                {
                    double ratio=c.LengthM/source.HeightM;piece.HeightM=c.LengthM;piece.MassKg=source.MassKg*ratio;piece.NaturalId=0;piece.CellsHigh=Math.Max(1,(int)Math.Ceiling(piece.HeightM/.1));
                    offcut=source.Copy();offcut.Id="offcut-"+Guid.NewGuid().ToString("N");offcut.NaturalId=0;offcut.Kind=PossessionKind.Branch;offcut.HeightM=source.HeightM-c.LengthM;offcut.MassKg=source.MassKg-piece.MassKg;offcut.Place=PossessionPlace.Ground;offcut.ContainerId="";offcut.CampOwner=null;offcut.BoundContainerId=null;offcut.GroundMoving=offcut.InFlight=false;offcut.CellsHigh=Math.Max(1,(int)Math.Ceiling(offcut.HeightM/.1));inventory.Items.Add(offcut);
                }
            }
            s.Materials.Add(piece);p.Revision++;return true;
        }
        public static double Work(CampBlueprint p,string key,double seconds)
        {
            if(!double.IsFinite(seconds)||seconds<0)throw new ArgumentException("Invalid construction work.");
            var c=QueryComponents(p).FirstOrDefault(c=>c.Key==key);if(c==null||c.Stage!=Stage(p)||!HasMaterial(p,c))return 0;
            return WorkContribution(p,c,seconds);
        }
        // The physical NPC worker retains its immutable component geometry;
        // callers check stage readiness before entering this allocation-free path.
        public static double WorkContribution(CampBlueprint p,CampComponent c,double seconds)
        {
            if(!double.IsFinite(seconds)||seconds<0)throw new ArgumentException("Invalid construction work.");
            if(c==null||!HasMaterial(p,c))return 0;
            var s=State(p,c);if(s==null){s=new CampPartState{Key=c.Key};p.Parts.Add(s);}double work=Math.Min(seconds,c.Seconds-s.WorkSeconds);s.WorkSeconds+=work;if(work>0&&s.WorkSeconds>=c.Seconds){p.Revision++;if(c.Kind==CampPartKind.Hull)MesolithicWaterworks.FinishHull(p);}return work;
        }
        public static double CoverFraction(CampBlueprint p)
        {var covers=Components(p).Where(c=>c.Kind==(p.Design==CampDesign.StoneWindbreak?CampPartKind.Stonework:CampPartKind.Cover)).ToArray();return covers.Length==0?0:covers.Sum(c=>Done(p,c)?Math.Min(c.Kg*1.2,Supplied(p,c))*(1-.65*(State(p,c)?.Weathering??0)):0)/covers.Sum(c=>c.Kg);}
        public static bool Thicken(CampBlueprint p,PlayerInventory inventory,string id,out string reason)
        {
            reason="";var source=inventory.Find(id);if(source==null||!CoverMaterial(p,source)||inventory.Crafts.Any(j=>PortableCrafting.Affects(j,id))){reason="Suitable loose covering is needed.";return false;}
            var part=Components(p).Where(c=>c.Kind==CampPartKind.Cover&&Done(p,c)&&Supplied(p,c)<c.Kg*2.5-.00001).OrderBy(c=>Supplied(p,c)/c.Kg).FirstOrDefault();
            if(part==null){reason="This covering is already substantial.";return false;}
            double take=Math.Min(source.MassKg,part.Kg*2.5-Supplied(p,part));var piece=source.Copy();piece.MassKg=take;piece.NaturalId=0;piece.Place=PossessionPlace.Ground;piece.ContainerId="";piece.CampOwner=null;
            if(take>=source.MassKg-1e-8)inventory.Items.Remove(source);else{source.MassKg-=take;piece.Id="cover-"+Guid.NewGuid().ToString("N");}
            State(p,part).Materials.Add(piece);p.Revision++;return true;
        }
        public static CampProtection Protection(CampBlueprint p,double x,double z,double windX,double windZ,double knownCover=-1)
        {
            if(PrimitiveWatercraft.Design(p.Design))return default;
            double cover=knownCover>=0?knownCover:CoverFraction(p);if(cover<=0)return default;
            if(p.Design==CampDesign.Windbreak||p.Design==CampDesign.StoneWindbreak)
            {double down=Math.Sign(windZ);if(down==0||z*down<0||z*down>Height(p)*3||Math.Abs(x-z*windX/Math.Max(.1,Math.Abs(windZ)))>p.WidthM*.5)return default;return new CampProtection(0,Math.Min(.95,.8*cover)*(1-z*down/(Height(p)*3)),0);}
            if(PermanentDwellings.Design(p.Design))
            {
                if(!p.Footprint.Contains(x,z))return default;
                bool opening=p.RoofEntry&&NeolithicConstruction.TryHatch(p,out var hatch)&&hatch.Contains(x,z);
                return new CampProtection(opening?0:Math.Min(.98,cover*.96),Math.Min(.96,cover*.94),opening?0:Math.Min(.98,cover*.95));
            }
            if(Math.Abs(x)>p.WidthM*.5||Math.Abs(z)>p.DepthM*.5)return default;
            if(p.Design==CampDesign.LeanTo)return new CampProtection(Math.Min(.96,cover*.8),Math.Min(.9,cover*(windZ>0?.65:.22)),Math.Min(.96,cover*.8));
            if(p.Design==CampDesign.BrushHut&&x*x+z*z<=p.WidthM*p.WidthM*.25)return new CampProtection(Math.Min(.98,cover*.92),Math.Min(.95,cover*.85),Math.Min(.98,cover*.92));
            return ShelterProtection(p,x,z,windX,windZ,cover);
        }
        public static bool StoreAccepts(CampBlueprint p,Possession item)
        {if(item==null)return false;if(p.Design==CampDesign.DryingRack)return CampRules.Cookable(item)&&!item.Burnt&&!item.Dried;
            if(p.Design==CampDesign.RaisedCache)return item.ContainerWidth==0&&item.MassKg<=25&&item.HeightM<=p.WidthM&&item.DepthM<=p.DepthM;
            if(p.Design==CampDesign.HideFrame)return CampRules.Hide(item)&&!item.Burnt;
            return p.Design==CampDesign.MaterialStore&&(p.Store==CampStore.Wood?WoodCrafting.Wood(item):p.Store==CampStore.Stone?StoneCrafting.Rock(item):item.Kind==PossessionKind.DryGrass||item.Kind==PossessionKind.LeafLitter||item.Kind==PossessionKind.ReedBundle||item.Kind==PossessionKind.BarkSheet);}
        public static double Volume(Possession p)=>WoodCrafting.Wood(p)?p.MassKg/220:StoneCrafting.Rock(p)?p.MassKg/1200:p.MassKg/55;
        public static bool Fits(CampBlueprint p,IEnumerable<Possession> contents,Possession item)
        {
            if(!Complete(p)||!StoreAccepts(p,item))return false;var all=contents.Where(c=>c.Id!=item.Id).ToArray();
            if(p.Design==CampDesign.DryingRack)
            {if(item.MassKg>1.5)return false;double left=0,right=0;foreach(var span in all.Concat(new[]{item}).Select(c=>Math.Max(.15,c.WidthM+.08)).OrderByDescending(v=>v)){if(left+span<=p.WidthM)left+=span;else if(right+span<=p.WidthM)right+=span;else return false;}return true;}
            if(p.Design==CampDesign.HideFrame)return all.Length==0&&item.WidthM<=p.WidthM&&item.HeightM<=Height(p);
            return Math.Max(item.HeightM,Math.Max(item.WidthM,item.DepthM))<=Math.Max(p.WidthM,p.DepthM)+.15&&all.Sum(Volume)+Volume(item)<=p.WidthM*p.DepthM*(p.Design==CampDesign.RaisedCache?.45:.6);
        }
        public static void Dry(Possession item,double seconds,double rain,double humidity,double wind,double temperature,bool smoke)
        {
            if(item.Dried||item.Burnt||!CampRules.Cookable(item))return;
            double rate=rain>.2||humidity>.93||temperature<0?0:(.2+Math.Max(0,wind)*.15)*(1-Math.Min(.95,humidity))*(smoke?2.5:1);
            item.DryingSeconds=Math.Max(0,item.DryingSeconds+seconds*rate-(rain>.2?seconds*.15:0));
            if(smoke&&rate>0)item.Smoked=true;
            if(item.DryingSeconds>=21600)
            {item.Dried=true;item.FoodKcalPerKg/=.45;Foraging.Resize(item,item.MassKg*.45);item.FoodWaterPerKg=.12;item.Tint*=.65;}
        }
        public static bool Deposit(CampObject camp,PlayerInventory inventory,string id,out string reason)
        {
            reason="";var p=inventory.Find(id);var plan=camp?.Blueprint;
            if(plan==null||p==null||inventory.Crafts.Any(j=>PortableCrafting.Affects(j,id))||!Fits(plan,inventory.Items.Where(i=>i.Place==PossessionPlace.CampStorage&&i.CampOwner==camp.Id),p)){reason="This item does not fit this store or rack.";return false;}
            p.Place=PossessionPlace.CampStorage;p.CampOwner=camp.Id;p.Position=camp.Position;p.ContainerId="";p.InFlight=p.GroundMoving=false;p.AttachedAnimal=0;p.AttachedHuman=0;p.GroundVelocity=p.GroundSpin=new V();plan.Revision++;return true;
        }
        public static void ValidateContents(CampState camp,PlayerInventory inventory)
        {
            var stores=camp.Objects.Where(c=>c.Blueprint!=null).ToDictionary(c=>c.Id);
            foreach(var item in inventory.Items.Where(i=>i.Place==PossessionPlace.CampStorage))
                if(item.CampOwner==null||!stores.TryGetValue(item.CampOwner,out var owner)||!Complete(owner.Blueprint)||(owner.Blueprint.Design==CampDesign.DryingRack?!CampRules.Cookable(item):!StoreAccepts(owner.Blueprint,item))||!double.IsFinite(item.Position.Length)||Math.Abs(item.Position.Length-1)>.00001)throw new ArgumentException("Invalid camp storage owner.");
        }
        public static void Validate(CampObject c)
        {
            var p=c.Blueprint;if(c.Kind!=CampKind.Blueprint){if(p!=null)throw new ArgumentException("Unexpected construction plan.");return;}
            if(p==null||(p.Version!=1&&p.Version!=2)||!double.IsFinite(p.ScreenHeightM)||p.ScreenHeightM<0||p.ScreenHeightM>2.2||!Enum.IsDefined(typeof(CampDesign),p.Design)||!Enum.IsDefined(typeof(CampCover),p.Cover)||!Enum.IsDefined(typeof(CampStore),p.Store)||p.Parts==null||p.Revision<0||c.Materials.Count>0||(c.CookingItems?.Count??0)>0)throw new ArgumentException("Invalid construction plan.");
            if(p.BuildingEra<0||p.BuildingEra>3||p.BuildingEra>0&&!PermanentDwellings.Design(p.Design))throw new ArgumentException("Invalid dwelling building tradition.");
            if(p.CivicHall&&(p.BuildingEra<=0||p.Design!=CampDesign.FreeformHouse))throw new ArgumentException("A public hall requires a later polygonal dwelling.");
            if(p.RulingHouseHall&&(!p.CivicHall||p.BuildingEra<3))throw new ArgumentException("A ruling-house audience hall requires the later public-hall building tradition.");
            if(p.StoneFootings&&!PermanentDwellings.Design(p.Design))throw new ArgumentException("Low stone footings require a dwelling outline.");
            if(!Enum.IsDefined(typeof(CampWall),p.Wall)||(!PermanentDwellings.Design(p.Design)&&(p.Wall!=CampWall.Wattle||p.FlatRoof||p.RoofEntry))||p.RoofEntry&&!p.FlatRoof)throw new ArgumentException("Invalid dwelling materials or roof access.");
            if(p.RoofEntry&&!NeolithicConstruction.TryHatch(p,out _))throw new ArgumentException("The roof hatch needs clear space within the actual outline.");
            var l=Limits(p.Design);if(!double.IsFinite(p.WidthM)||!double.IsFinite(p.DepthM)||p.WidthM<l.minW||p.WidthM>l.maxW||p.DepthM<l.minD||p.DepthM>l.maxD||p.Design==CampDesign.BrushHut&&p.DepthM!=p.WidthM)throw new ArgumentException("Invalid construction dimensions.");
            if(Round(p.Design)&&p.DepthM!=p.WidthM)throw new ArgumentException("Invalid round construction footprint.");
            if(p.FloorHeights!=null&&(p.FloorHeights.Length!=9||p.FloorHeights.Any(f=>!double.IsFinite(f)||Math.Abs(f)>2)))throw new ArgumentException("Invalid construction footing survey.");
            if(p.EntranceGroundHeights!=null&&(!PermanentDwellings.Design(p.Design)||p.EntranceGroundHeights.Length!=2||p.EntranceGroundHeights.Any(f=>!double.IsFinite(f))))throw new ArgumentException("Invalid exterior entrance ground survey.");
            var defs=Components(p).ToDictionary(d=>d.Key);var keys=new HashSet<string>();
            foreach(var s in p.Parts)
            {if(s==null||!keys.Add(s.Key)||!defs.TryGetValue(s.Key,out var d)||s.Materials==null||!double.IsFinite(s.Weathering)||s.Weathering<0||s.Weathering>1||!double.IsFinite(s.WorkSeconds)||s.WorkSeconds<0||s.WorkSeconds>d.Seconds+.001||s.Materials.Any(i=>!Suitable(p,d,i))||d.Kg==0&&s.Materials.Count>1||d.Kg>0&&s.Materials.Sum(i=>i.MassKg)>d.Kg*(d.Kind==CampPartKind.Cover?2.5:1)+.001)throw new ArgumentException("Invalid construction contribution.");}
        }
    }
}
