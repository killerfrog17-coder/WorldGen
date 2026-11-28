using System;
using System.Collections.Generic;
using System.Threading;
using WorldGen.Core;

namespace WorldGen.Presentation
{
    /// <summary>A local mesh span. Heights are absolute terrain elevations; lengths
    /// are physical rendered metres (planet radius * terrain.HorizontalScale).</summary>
    public sealed class LocalCaveSection
    {
        public int Id;
        public V Start,End,StartRight,EndRight;
        public double StartFloorM,EndFloorM,WidthM,HeightM,AsymmetryM,ProfilePhase;
        public bool Room;
        public int[] Links=Array.Empty<int>();
        public V Center(double t)=>(Start*(1-t)+End*t).Unit;
        public V Right(double t)=>V.Tangent(Center(t),StartRight*(1-t)+EndRight*t);
        // Identical endpoint profiles join adjacent sections. Natural widening
        // stays inside the section; there is no assumption of rectangular rooms.
        public double WidthAt(double t)=>WidthM*(1+(Room?1.65:.18)*Bulge(t));
        public double HeightAt(double t)=>HeightM*(1+(Room?.45:.12)*Bulge(t));
        public double FloorAt(double t)=>StartFloorM+(EndFloorM-StartFloorM)*t;
        static double Bulge(double t){double s=Math.Sin(Math.PI*Math.Max(0,Math.Min(1,t)));return s*s;}
        /// <summary>Shared continuous mesh/support profile. Centre72% is a gently
        /// tilted floor; margins rise into the walls. Asymmetry vanishes at joints.</summary>
        public bool Profile(double t,double lateralM,out double floorM,out double ceilingM)
        {
            double x=Math.Abs(lateralM)/(WidthAt(t)*.5),h=HeightAt(t);floorM=ceilingM=0;
            if(t<0||t>1||x>1)return false;
            double side=Math.Max(0,(x-.72)/.28),signed=lateralM/(WidthAt(t)*.5),skew=AsymmetryM*Bulge(t)*signed;
            floorM=FloorAt(t)+h*.4*side*side+skew*.2;
            ceilingM=FloorAt(t)+h*(.55+.45*Math.Sqrt(Math.Max(0,1-x*x)))+skew*(1-x*x);
            // Broad dissolution scallops, shared by shell and collision. Portal
            // phase is common to the system; axial relief vanishes at joints.
            ceilingM+=h*(.065*(Math.Sin(signed*7+ProfilePhase)+.45*Math.Sin(signed*15-ProfilePhase))*(.2+.8*(1-x*x))
                +.08*Math.Sin(ProfilePhase+t*13+signed*5)*Bulge(t)*(1-x*x));
            return true;
        }
        public bool Coordinates(V point,double radiusM,out double t,out double lateralM)
        {
            V direction=V.Tangent(Start,End);double length=V.Dot(End-Start,direction)*radiusM;
            t=length>0?V.Dot(point-Start,direction)*radiusM/length:0;
            lateralM=V.Dot(point-Center(Math.Max(0,Math.Min(1,t))),Right(Math.Max(0,Math.Min(1,t))))*radiusM;
            return length>0&&t>=-1e-5&&t<=1.00001;
        }
        public bool TryFloor(V point,double radiusM,out double floorM,out double ceilingM)
        {
            floorM=ceilingM=0;
            return Coordinates(point,radiusM,out double t,out double lateral)&&Profile(Math.Max(0,Math.Min(1,t)),lateral,out floorM,out ceilingM);
        }
    }

    public sealed class LocalCaveSystem
    {
        public ulong Id;
        public V Entrance;
        public double EntranceFloorM,HeadingDeg,DrainageLevelM,MinimumCoverM;
        public LocalCaveSection[] Sections=Array.Empty<LocalCaveSection>();
    }

    /// <summary>Sparse fixed planet-shell candidates, surveyed locally on demand.
    /// No world mutation, frame-relative seeds, worldwide cave cache or erosion replay.
    /// A survey result is deterministic regardless of query order or local reanchoring.</summary>
    public sealed class LocalCaveSystems
    {
        public const string Version="local-limestone-caves-1";
        public const double GridM=1024,MaximumSurveyRadiusM=5000;
        public const int MaximumSystems=32;
        readonly World world;
        readonly LocalTerrain terrain;
        readonly double radius;
        readonly int seed;

        public LocalCaveSystems(World world,LocalTerrain terrain)
        {
            this.world=world??throw new ArgumentNullException(nameof(world));
            this.terrain=terrain??throw new ArgumentNullException(nameof(terrain));
            if(world.Surface.Cells.Length==0||terrain.SourceSeed!=world.Recipe.Seed)throw new ArgumentException("A matching completed terrain is required.");
            radius=terrain.RadiusM*terrain.HorizontalScale;seed=world.Recipe.Seed;
        }
        static uint Hash(int x,int y,int z,int seed)=>Rng.Mix(unchecked((uint)seed^(uint)x*73856093u^(uint)y*19349663u^(uint)z*83492791u));
        static ulong Identity(int x,int y,int z)
        {
            const int offset=1048576;
            if(x< -offset||x>=offset||y< -offset||y>=offset||z< -offset||z>=offset)throw new ArgumentOutOfRangeException("Planet exceeds cave address range.");
            return 0x8000000000000000UL|((ulong)(x+offset)<<42)|((ulong)(y+offset)<<21)|(uint)(z+offset);
        }
        bool Candidate(int x,int y,int z,out V at,out uint hash)
        {
            hash=Hash(x,y,z,seed);at=default;
            // Most shell cells never acquire terrain patches or fine samples.
            if((hash&65535)>14417)return false;
            var raw=new V((x+.5)*GridM,(y+.5)*GridM,(z+.5)*GridM);
            if(Math.Abs(raw.Length-radius)>GridM*.52)return false;
            at=raw.Unit;return true;
        }
        bool Separated(int x,int y,int z,V at,uint hash)
        {
            for(int k=z-1;k<=z+1;k++)for(int j=y-1;j<=y+1;j++)for(int i=x-1;i<=x+1;i++)
            {
                if(i==x&&j==y&&k==z||!Candidate(i,j,k,out V other,out uint priority))continue;
                if(priority>hash||priority==hash&&Identity(i,j,k)>Identity(x,y,z))continue;
                if((other-at).Length*radius<384)return false;
            }
            return true;
        }
        bool Province(V at)
        {
            int cell=terrain.NearestCell(at);
            bool Suitable(int i)
            {
                var p=terrain.Profile(i);
                return world.ElevationM[i]>12&&p.Ground.RockWeight((int)RockFamily.Limestone)>.5&&p.HillHeightM+p.MountainHeightM>12;
            }
            if(Suitable(cell))return true;
            foreach(int neighbour in world.Surface.Cells[cell].Neighbors)if(Suitable(neighbour))return true;
            return false;
        }
        public LocalCaveSystem[] Survey(V centre,double radiusM,CancellationToken token=default)
        {
            token.ThrowIfCancellationRequested();
            if(!double.IsFinite(radiusM)||radiusM<0||radiusM>MaximumSurveyRadiusM||!double.IsFinite(centre.Length)||centre.Length<.9)throw new ArgumentOutOfRangeException(nameof(radiusM));
            centre=centre.Unit;
            V metres=centre*radius;
            int ix=(int)Math.Floor(metres.X/GridM),iy=(int)Math.Floor(metres.Y/GridM),iz=(int)Math.Floor(metres.Z/GridM);
            int reach=(int)Math.Ceiling((radiusM+112)/GridM)+1;
            var result=new List<LocalCaveSystem>();
            for(int z=iz-reach;z<=iz+reach;z++)for(int y=iy-reach;y<=iy+reach;y++)for(int x=ix-reach;x<=ix+reach;x++)
            {
                token.ThrowIfCancellationRequested();
                if(!Candidate(x,y,z,out V at,out uint hash)||(at-centre).Length*radius>radiusM+112||!Separated(x,y,z,at,hash)||!Province(at))continue;
                // Fixed candidate-local survey, never a stencil relative to the visitor.
                var patch=terrain.Patch(at,320/terrain.HorizontalScale);
                V east=V.Cross(Math.Abs(at.Z)<.99?new V(0,0,1):new V(0,1,0),at).Unit,north=V.Cross(at,east).Unit;
                LocalCaveSystem? chosen=null;
                for(int probe=0;probe<9;probe++)
                {
                    token.ThrowIfCancellationRequested();
                    double angle=(probe-1)*Math.PI/4;
                    V mouth=probe==0?at:Offset(at,east*(96*Math.Cos(angle))+north*(96*Math.Sin(angle)),radius);
                    if(TryDescribe(Identity(x,y,z),mouth,radius,seed,patch.Sample,token,out var cave)){chosen=cave;break;}
                }
                if(chosen!=null&&(chosen.Entrance-centre).Length*radius<=radiusM)result.Add(chosen);
            }
            result.Sort((a,b)=>a.Id.CompareTo(b.Id));
            if(result.Count>MaximumSystems)result.RemoveRange(MaximumSystems,result.Count-MaximumSystems);
            return result.ToArray();
        }
        static V Offset(V p,V displacement,double radius)=>(p+displacement/radius).Unit;
        static bool DryRock(LocalTerrainSample s)=>double.IsFinite(s.ElevationM)&&s.ElevationM>8&&!s.Underwater&&s.OceanInfluence<.08&&s.GlacialInfluence<.5&&s.Ground.RockWeight((int)RockFamily.Limestone)>=.55;
        /// <summary>Fixed-site physical admission used by Survey and analytical
        /// fixtures. This never forces a cave into a rejected landscape.</summary>
        public static bool TryDescribe(ulong id,V mouth,double radiusM,int seed,Func<V,LocalTerrainSample> sample,CancellationToken token,out LocalCaveSystem? cave)
        {
            cave=null;token.ThrowIfCancellationRequested();
            if(sample==null||!double.IsFinite(radiusM)||radiusM<=0)throw new ArgumentException("A finite terrain sampler and radius are required.");
            var s=sample(mouth);if(!DryRock(s))return false;
            V east=V.Cross(Math.Abs(mouth.Z)<.99?new V(0,0,1):new V(0,1,0),mouth).Unit,north=V.Cross(mouth,east).Unit;
            double dx=(sample(Offset(mouth,east*6,radiusM)).ElevationM-sample(Offset(mouth,east*-6,radiusM)).ElevationM)/12;
            double dz=(sample(Offset(mouth,north*6,radiusM)).ElevationM-sample(Offset(mouth,north*-6,radiusM)).ElevationM)/12;
            double slope=Math.Sqrt(dx*dx+dz*dz);if(!double.IsFinite(slope)||slope<.72||slope>3.5)return false;
            V forward=(east*dx+north*dz).Unit,right=V.Cross(forward,mouth).Unit;
            var random=new Rng(seed,"local-solution-cave-1",unchecked((int)(id^(id>>32))));
            double width=2.5+random.Unit()*.65,height=2.5+random.Unit()*.4;
            var nodes=new V[5];var floors=new double[5];nodes[0]=mouth;floors[0]=s.ElevationM+.03;
            double bend=(random.Unit()<.5?-1:1)*(.14+.12*random.Unit());
            for(int i=0;i<4;i++)
            {
                double turn=i==0?0:i==1?bend:i==2?bend*.4:-bend*.25;
                V direction=(forward*Math.Cos(turn)+right*Math.Sin(turn)).Unit;
                double length=i==0?12:i==3?11+random.Unit()*3:14+random.Unit()*6;
                nodes[i+1]=Offset(nodes[i],direction*length,radiusM);
                floors[i+1]=floors[i]-(i==0?.25:.3+random.Unit()*.4);
            }
            var rights=new V[5];
            for(int i=0;i<5;i++)
            {
                V tangent=i==0?V.Tangent(nodes[i],nodes[i+1]):i==4?V.Tangent(nodes[i-1],nodes[i]):(V.Tangent(nodes[i-1],nodes[i])+V.Tangent(nodes[i],nodes[i+1])).Unit;
                rights[i]=V.Cross(tangent,nodes[i]).Unit;
            }
            var sections=new LocalCaveSection[4];
            double minimumCover=double.PositiveInfinity;
            for(int i=0;i<4;i++)
            {
                var section=new LocalCaveSection{Id=i,Start=nodes[i],End=nodes[i+1],StartRight=rights[i],EndRight=rights[i+1],
                    StartFloorM=floors[i],EndFloorM=floors[i+1],WidthM=width,HeightM=height,AsymmetryM=(random.Unit()-.5)*.6,ProfilePhase=(Rng.Mix(unchecked((uint)id))%8192)*.001,Room=i==3,
                    Links=i==0?new[]{1}:i==3?new[]{2}:new[]{i-1,i+1}};
                sections[i]=section;
                // The first span is the sole exposed entrance throat. Every
                // later roof and side must remain covered, including room bulges.
                for(int j=i==0?4:0;j<=4;j++)
                {
                    token.ThrowIfCancellationRequested();double t=j/4d;
                    V center=section.Center(t),side=section.Right(t);
                    double roof=section.FloorAt(t)+section.HeightAt(t)*1.18+Math.Abs(section.AsymmetryM)*.4;
                    foreach(double lateral in new[]{-1d,0,1d})
                    {
                        V point=Offset(center,side*(lateral*(section.WidthAt(t)*.5+1)),radiusM);
                        var cover=sample(point);
                        if(!DryRock(cover)||cover.WaterMaskM>=0&&double.IsFinite(cover.WaterSurfaceM)&&cover.WaterSurfaceM>section.FloorAt(t)-2)return false;
                        double depth=cover.ElevationM-roof;
                        if(depth<2.5)return false;
                        minimumCover=Math.Min(minimumCover,depth);
                    }
                }
            }
            double drainage=floors[0];
            foreach(double distance in new[]{24d,48d,96d})
            {
                token.ThrowIfCancellationRequested();var lower=sample(Offset(mouth,forward*-distance,radiusM));
                if(lower.Underwater||lower.OceanInfluence>=.08)return false;
                drainage=Math.Min(drainage,lower.ElevationM);
            }
            drainage=Math.Max(0,drainage);
            if(floors[4]-drainage<3)return false;
            cave=new LocalCaveSystem{Id=id,Entrance=mouth,EntranceFloorM=floors[0],HeadingDeg=(Math.Atan2(V.Dot(forward,east),V.Dot(forward,north))*180/Math.PI+360)%360,
                DrainageLevelM=drainage,MinimumCoverM=minimumCover,Sections=sections};
            return true;
        }
    }
}
