using WorldGen.Core;
using WorldGen.Serialization;

static class LaterDwellingTests
{
    // Sweep a 48cm-wide, 1.92m-tall body from outside to inside the real
    // entrance. Build the same member prisms/panel faces used by the shared
    // render/collision builder, rather than checking only wall panel centres.
    static string[] DoorwayObstructions(CampBlueprint plan)
    {
        var entry=PermanentDwellings.Entrance(plan);var outward=PermanentDwellings.EntranceOutward(plan);var along=new V(-outward.Z,0,outward.X);
        V Box(V p)=>new V(V.Dot(p-entry,along),p.Y-entry.Y-.98,V.Dot(p-entry,outward)-.45);
        bool Triangle(V a,V b,V c)
        {
            a=Box(a);b=Box(b);c=Box(c);var ab=b-a;var ac=c-a;var normal=V.Cross(ab,ac);if(normal.Length<1e-10)return false;
            bool Separated(V axis)
            {
                double radius=.24*Math.Abs(axis.X)+.96*Math.Abs(axis.Y)+1.65*Math.Abs(axis.Z);
                double x=V.Dot(a,axis),y=V.Dot(b,axis),z=V.Dot(c,axis);
                return Math.Min(x,Math.Min(y,z))>radius+1e-8||Math.Max(x,Math.Max(y,z))< -radius-1e-8;
            }
            var axes=new[]{new V(1,0,0),new V(0,1,0),new V(0,0,1)};
            if(axes.Any(Separated)||Separated(normal))return false;
            foreach(var edge in new[]{ab,ac,c-b})foreach(var axis in axes)if(Separated(V.Cross(edge,axis)))return false;
            return true;
        }
        var blocked=new HashSet<string>();
        foreach(var part in CampBlueprints.Components(plan))
        {
            bool hit=false;void Quad(V a,V b,V c,V d){hit|=Triangle(a,b,c)||Triangle(a,c,d);}
            var p=part.Points;
            if(p.Length==2)
            {
                var direction=(p[1]-p[0]).Unit;var x=V.Cross(direction,Math.Abs(direction.Y)>.9?new V(0,0,1):new V(0,1,0)).Unit*(part.WidthM*.5);var z=V.Cross(x.Unit,direction)*(part.WidthM*.5);
                var a=p[0];var c=p[1];
                Quad(a-x-z,c-x-z,c+x-z,a+x-z);Quad(a+x-z,c+x-z,c+x+z,a+x+z);Quad(a+x+z,c+x+z,c-x+z,a-x+z);Quad(a-x+z,c-x+z,c-x-z,a-x-z);Quad(a-x-z,a+x-z,a+x+z,a-x+z);Quad(c-x+z,c+x+z,c+x-z,c-x-z);
            }
            else if((part.Kind==CampPartKind.Wall||part.Kind==CampPartKind.Door)&&p.Length==4)
            {
                bool door=part.Kind==CampPartKind.Door,stone=!door&&(part.Key.StartsWith("later-footing-",StringComparison.Ordinal)||plan.Wall==CampWall.Stone);
                var across=V.Cross((p[1]-p[0]).Unit,new V(0,1,0)).Unit*(door?part.WidthM*.5:stone?.19:NeolithicConstruction.WallWidth(plan.Wall)*.5);
                var a=p[0];var c=p[1];var d=p[2];var e=p[3];
                Quad(a+across,c+across,d+across,e+across);Quad(c-across,a-across,e-across,d-across);Quad(a-across,a+across,e+across,e-across);Quad(c+across,c-across,d-across,d+across);Quad(e-across,e+across,d+across,d-across);
            }
            else for(int i=0;i+3<p.Length;i+=4)Quad(p[i],p[i+1],p[i+2],p[i+3]);
            if(hit)blocked.Add(part.Key+" ("+part.Name+")");
        }
        return blocked.ToArray();
    }
    public static void Run()
    {
        int checks=0;void Check(bool condition,string message){checks++;if(!condition)throw new Exception(message);}
        var people=new ForagerBandSample{Id=71,People=12000,HouseholdSlotCount=2400,Techniques=Enumerable.Repeat(true,ForagerTechnology.Count).ToArray(),Members=Array.Empty<ForagerPersonSample>()};
        var site=new HumanCampSite{Id=91,Design=CampDesign.FreeformHouse,Cover=CampCover.Reed,Wall=CampWall.Daub,PermanentBase=true,ShelterAvailable=true,ShelterWidth=5.5,ShelterDepth=7,BuildingEra=3,StoneFootings=true};
        site.StreetLayout=CityStreetLayout.Prepare(42,site.Id,(x,z)=>new CityStreetGround(100));
        site.SettlementRadiusM=HumanCampLayout.SettlementRadius(people,site,42);
        var plans=Enumerable.Range(0,16).Select(slot=>HumanCampLayout.HouseholdSlotPlan(people,slot,site,42)).ToArray();
        Check(plans.Any(p=>p.Footprint.Vertices.Length>4)&&plans.Any(p=>p.Footprint.Vertices.Length==4),"A town contains actual recessed and rectangular floor polygons.");
        foreach(var plan in plans.Take(4))
        {
            plan.Footprint.Validate();var components=CampBlueprints.Components(plan);
            Check(components.All(p=>p.Points.All(v=>double.IsFinite(v.X+v.Y+v.Z)))&&components.Select(p=>p.Key).Distinct().Count()==components.Count,"Joined house components have unique finite construction geometry.");
            var house=new CampObject{Id="test-house",Kind=CampKind.Blueprint,Position=new V(1,0,0),Blueprint=plan};
            HumanCampLayout.FitShelter(house,new double[9]);CampBlueprints.Validate(house);
            Check(CampBlueprints.Complete(plan),"Generated later house is actually supplied and worked under ordinary construction rules.");
            Check(plan.Parts.Where(p=>p.Key.StartsWith("later-footing-")).All(p=>p.Materials.All(m=>m.Kind==PossessionKind.LargeRock)),"Stone foundations hold real stone independently from daub upper walls.");
            var entry=PermanentDwellings.Entrance(plan);double doorY=PermanentDwellings.Floor(plan)+1;
            bool Blocked(CampComponent panel)
            {
                var a=panel.Points[0];var b=panel.Points[1];var delta=b-a;double t=((entry.X-a.X)*delta.X+(entry.Z-a.Z)*delta.Z)/(delta.X*delta.X+delta.Z*delta.Z);
                if(t<0||t>1)return false;var q=a+delta*t;if(Math.Sqrt((q.X-entry.X)*(q.X-entry.X)+(q.Z-entry.Z)*(q.Z-entry.Z))>.02)return false;
                return doorY>=Math.Min(a.Y,b.Y)&&doorY<=panel.Points[2].Y;
            }
            Check(!components.Where(p=>p.Kind==CampPartKind.Wall).Any(Blocked),"The entrance remains a physical opening rather than a painted doorway.");
            var closedDoor=components.Single(p=>p.Kind==CampPartKind.Door);var closedSpan=closedDoor.Points[1]-closedDoor.Points[0];
            Check(CampBlueprints.State(plan,closedDoor).Materials.All(m=>m.Kind==PossessionKind.WoodBoard)&&Math.Abs(CampBlueprints.Supplied(plan,closedDoor)-24)<1e-8,"The fitted door contains its finite actual plank mass.");
            plan.GateOpen=true;var openDoor=CampBlueprints.Components(plan).Single(p=>p.Kind==CampPartKind.Door);var openSpan=openDoor.Points[1]-openDoor.Points[0];
            Check((openDoor.Points[0]-closedDoor.Points[0]).Length<1e-8&&Math.Abs(V.Dot(closedSpan,openSpan))<1e-8&&CampBlueprints.Complete(plan),"Opening rotates the same supplied door around its fixed pivot without losing materials or cached construction completion.");
            plan.GateOpen=false;
            Check(components.Any(p=>p.Name=="Room partition")&&components.Any(p=>p.Name=="Window lintel"),"House includes a separated rear room and framed window openings.");
            Check(Math.Abs(CampBlueprints.Height(plan)-LaterDwellings.Roof(plan,new V()))<1e-8,"Roof support and visible house bounds share one height definition.");
            var copy=plan.Copy();Check(copy.BuildingEra==plan.BuildingEra&&copy.Footprint.Area==plan.Footprint.Area&&copy.Parts.Count==plan.Parts.Count,"Current-version copied houses retain architectural geometry and real materials.");
            // Geometry cache must observe an era change even without Revision.
            double before=CampBlueprints.Height(plan);plan.BuildingEra=0;
            Check(CampBlueprints.Height(plan)<before&&!CampBlueprints.Complete(plan),"Changing architectural era invalidates cached part geometry rather than reusing the previous roof.");
        }
        // Different edge lengths exercise odd/even stud spacing; include the
        // actual recessed smith-house outline and stone/daub construction.
        foreach(var wall in new[]{CampWall.Daub,CampWall.Stone})foreach(double width in new[]{5.5,7d,8d})
        {
            var plan=plans[1].Copy();plan.WidthM=width;plan.DepthM=8;plan.Footprint=BuildingFootprint.Rectangle(width,8);plan.Wall=wall;plan.BuildingEra=3;plan.GateOpen=true;plan.Parts.Clear();
            var blocked=DoorwayObstructions(plan);
            Check(blocked.Length==0,"Open joined doorway has a swept body corridor through actual timber/stone triangles: "+string.Join(", ",blocked));
            plan.GateOpen=false;blocked=DoorwayObstructions(plan);
            Check(blocked.Length==1&&blocked[0].StartsWith("later-door "),"The actual closed leaf alone blocks the otherwise usable doorway.");
            double perimeter=plan.Footprint.Vertices.Select((a,i)=>(plan.Footprint.Vertices[(i+1)%plan.Footprint.Vertices.Length]-a).Length).Sum();
            Check(Math.Abs(CampBlueprints.Components(plan).Where(p=>p.Name=="Stone foundation").Sum(p=>p.Kg)-perimeter*.4*1800)<1e-6,"Door threshold redistributes the same finite foundation stock below the opening.");
        }
        var smithDoor=plans[1].Copy();smithDoor.BuildingEra=3;smithDoor.GateOpen=true;
        Check(DoorwayObstructions(smithDoor).Length==0,"The actual generated L-plan smith household has a clear open-door body corridor.");
        var raised=smithDoor.Copy();raised.Parts.Clear();raised.EntranceGroundHeights=new[]{-.35,-.1};var raisedHouse=new CampObject{Id="raised-smith-house",Kind=CampKind.Blueprint,Position=new V(1,0,0),Blueprint=raised};
        HumanCampLayout.FitShelter(raisedHouse,new[]{-.5,-.3,-.1,-.2,0d,.2,.1,.3,.5});
        var raisedParts=CampBlueprints.Components(raised);var earth=raisedParts.Single(c=>c.Key=="house-earth");var ramp=PermanentDwellings.EntranceRamp(raised);
        foreach(var point in ramp)Check(earth.Points.Any(v=>(v-point).Length<1e-9),"The later entry ramp is actual worked earth geometry used by rendering and collision.");
        Check(earth.Seconds>raised.Footprint.Area*300&&raisedParts.Single(c=>c.Key=="later-floor").Kg==raised.Footprint.Area*.6,"Actual ramp area adds worked earth preparation without fabricating extra indoor floor-mat stock.");
        var earthState=CampBlueprints.State(raised,earth);double earthWork=earthState.WorkSeconds;earthState.WorkSeconds=earth.Seconds*.5;
        Check(!PermanentDwellings.GroundPrepared(raised),"An unfinished actual later ramp/floor earthwork does not grant prepared support.");earthState.WorkSeconds=earthWork;
        Check(PermanentDwellings.GroundPrepared(raised)&&CampBlueprints.Complete(raised),"The same actually worked/material-backed later house admits its finished floor and ramp.");
        bool TriangleHeight(V a,V b,V c,V point,out double height)
        {
            double det=(b.Z-c.Z)*(a.X-c.X)+(c.X-b.X)*(a.Z-c.Z);height=0;if(Math.Abs(det)<1e-12)return false;
            double u=((b.Z-c.Z)*(point.X-c.X)+(c.X-b.X)*(point.Z-c.Z))/det,v=((c.Z-a.Z)*(point.X-c.X)+(a.X-c.X)*(point.Z-c.Z))/det,w=1-u-v;
            if(u< -1e-8||v< -1e-8||w< -1e-8)return false;height=u*a.Y+v*b.Y+w*c.Y;return true;
        }
        var entryRaised=PermanentDwellings.Entrance(raised);var outwardRaised=PermanentDwellings.EntranceOutward(raised);
        var outside=PermanentDwellings.EntranceRampOuter(raised);
        Check(outside.Left.Y==-.35&&outside.Right.Y==-.1&&Math.Abs(PermanentDwellings.GroundAt(raised,outside.Left.X,outside.Left.Z)-outside.Left.Y)>.1,"Ramp endpoints use independently surveyed exterior terrain rather than clamping the indoor footing grid or adding a2cm step.");
        foreach(double along in new[]{0d,.25,.5,.75,1d})
        {
            var boundary=outside.Left+(outside.Right-outside.Left)*along;double actualGround=-.35+(.35-.1)*along;
            bool found=TriangleHeight(ramp[0],ramp[1],ramp[2],boundary,out double height)||TriangleHeight(ramp[0],ramp[2],ramp[3],boundary,out height);
            Check(found&&Math.Abs(height-actualGround)<1e-9,"The full outer ramp edge meets the actual exterior ground plane without a height jump.");
            var inside=boundary-outwardRaised*.00001;
            found=TriangleHeight(ramp[0],ramp[1],ramp[2],inside,out height)||TriangleHeight(ramp[0],ramp[2],ramp[3],inside,out height);
            Check(found&&Math.Abs(height-actualGround)<.00002,"Supported motion remains continuous immediately inside the actual exterior ramp boundary.");
        }
        foreach(double distance in new[]{-.06,0d,.03,.45,.9,1.4,1.8})
        {
            var point=entryRaised+outwardRaised*distance;double expected;
            if(!TriangleHeight(ramp[0],ramp[1],ramp[2],point,out expected)&&!TriangleHeight(ramp[0],ramp[2],ramp[3],point,out expected))expected=PermanentDwellings.Floor(raised);
            double drawn=double.NegativeInfinity;
            for(int i=0;i<earth.Points.Length;i+=4)
            {
                var q=earth.Points;if(TriangleHeight(q[i],q[i+1],q[i+2],point,out double y))drawn=Math.Max(drawn,y);
                if(TriangleHeight(q[i],q[i+2],q[i+3],point,out y))drawn=Math.Max(drawn,y);
            }
            Check(double.IsFinite(drawn)&&Math.Abs(drawn-expected)<1e-8,"Analytic support matches the top actual earth triangle continuously through the later ramp/floor join.");
        }
        var savedRaised=WorldJson.Read<CampObject>(WorldJson.Write(raisedHouse));CampBlueprints.Validate(savedRaised);
        Check(savedRaised.Blueprint.EntranceGroundHeights.SequenceEqual(raised.EntranceGroundHeights)&&WorldJson.Write(PermanentDwellings.EntranceRamp(savedRaised.Blueprint))==WorldJson.Write(ramp),"Current saved construction retains the exact surveyed ramp/collision shape.");
        var copiedRaised=raised.Copy();copiedRaised.EntranceGroundHeights[0]-=.2;
        Check(raised.EntranceGroundHeights[0]==-.35&&!ReferenceEquals(copiedRaised.EntranceGroundHeights,raised.EntranceGroundHeights),"Copied buildings own their exterior survey independently.");
        Check(CampBlueprints.Complete(raised),"Actual completed earthwork warms the component query cache.");
        raised.EntranceGroundHeights[0]-=1;
        Check(!CampBlueprints.Complete(raised)&&CampBlueprints.Stage(raised)==0,"In-place exterior survey changes invalidate cached geometry/work requirements without a revision bump.");
        raised.EntranceGroundHeights[0]=-.35;
        Check(CampBlueprints.Complete(raised),"Restoring the same surveyed shape restores completion with the same finite work/materials.");
        foreach(var invalid in new[]{new[]{0d},new[]{double.NaN,0d}})
        {
            var bad=raisedHouse.Copy();bad.Blueprint.EntranceGroundHeights=invalid;bool rejected=false;
            try{CampBlueprints.Validate(bad);}catch(ArgumentException){rejected=true;}
            Check(rejected,"Malformed or nonfinite exterior survey cannot enter a saved physical building.");
        }
        var polity=new ForagerPolity{Id=0,CapitalBand=people.Id,Government="Ruling house"};
        var f=new ForagerState{RegionPolity=new[]{0},Polities=new[]{polity}};
        Check(HumanCampLayout.IsRulingHouseCapital(f,people),"The actual active ruling-house capital is eligible for its audience hall.");
        polity.Government="Council";Check(!HumanCampLayout.IsRulingHouseCapital(f,people),"A council government does not receive a dynastic audience hall.");
        polity.Government="Ruling house";polity.CapitalBand++;
        Check(!HumanCampLayout.IsRulingHouseCapital(f,people),"Other towns in the same state do not acquire the capital building.");
        polity.CapitalBand=people.Id;polity.EndedYear=1;
        Check(!HumanCampLayout.IsRulingHouseCapital(f,people),"An ended state cannot commission a new capital hall.");
        site.RulingHouseCapital=true;site.BuildingEra=2;
        Check(!HumanCampLayout.CivicHallPlan(site,42).RulingHouseHall,"Earlier building practices retain their assembly hall.");
        site.BuildingEra=3;var audience=HumanCampLayout.CivicHallPlan(site,42);var assembly=audience.Copy();assembly.RulingHouseHall=false;
        Check(audience.RulingHouseHall&&audience.Footprint.Vertices.Length==8&&audience.Footprint.Area<160&&audience.Footprint.Bounds==(-5d,-8d,5d,8d)&&!audience.Footprint.Contains(4.5,4)&&audience.Footprint.Contains(4.5,-6),"The capital has a real T-plan rear range within the unchanged supported10x16m envelope, not a rectangular bounding plot.");
        var audienceObject=new CampObject{Id="audience-hall",Kind=CampKind.Blueprint,Position=new V(1,0,0),Blueprint=audience};
        HumanCampLayout.FitShelter(audienceObject,new double[9]);CampBlueprints.Validate(audienceObject);
        var parts=CampBlueprints.Components(audience);
        audience.GateOpen=true;Check(DoorwayObstructions(audience).Length==0,"The actual capital hall entrance clears the same humanoid sweep.");audience.GateOpen=false;
        Check(CampBlueprints.Complete(audience)&&parts.Any(p=>p.Name=="Private council chamber partition")&&parts.Count(p=>p.Name=="Audience dais timber")==7&&parts.Count(p=>p.Name=="High-seat back post")==2&&parts.Select(p=>p.Key).Distinct().Count()==parts.Count,"The separated rear chambers, low dais and high seat are finite supplied/worked ordinary construction parts.");
        Check(parts.Where(p=>p.Name=="Audience dais timber").All(p=>p.Points.All(q=>Math.Abs(q.X)<=2.25&&q.Z>=-4.85&&q.Z<=-3.4))&&audience.Footprint.Contains(3,-4)&&audience.Footprint.Contains(0,-5.6)&&PermanentDwellings.Entrance(audience).Z==8,"The dais leaves side aisles and the rear screen passage clear, with the ordinary entrance at the front.");
        var reloaded=WorldJson.Read<CampBlueprint>(WorldJson.Write(audience));
        Check(reloaded.RulingHouseHall&&WorldJson.Write(CampBlueprints.Components(reloaded))==WorldJson.Write(parts)&&WorldJson.Write(HumanCampLayout.CivicHallPlan(site,42).Footprint)==WorldJson.Write(reloaded.Footprint),"Copied/saved and freshly projected capital plans retain exactly the same near/far outline and complete component geometry.");
        Check(CampBlueprints.Name(audience)=="Ruling-house audience hall"&&CampBlueprints.Name(assembly)=="Public assembly hall","Inspection distinguishes the authority building from an ordinary house or shared assembly hall.");
        var oldAssembly=HumanCampLayout.CivicHallPlan(new HumanCampSite{Id=site.Id,BuildingEra=3,Wall=CampWall.Daub,Cover=CampCover.Reed},42);
        var retainedAssembly=HumanCampLayout.CivicHallPlan(site,42,oldAssembly);
        site.RulingHouseCapital=false;var retainedAudience=HumanCampLayout.CivicHallPlan(site,42,reloaded);
        Check(!retainedAssembly.RulingHouseHall&&retainedAssembly.Footprint.Vertices.Length==4&&retainedAudience.RulingHouseHall&&WorldJson.Write(retainedAudience)==WorldJson.Write(reloaded)&&!ReferenceEquals(retainedAudience,reloaded),"Observed/saved halls retain their exact physical plan in far projection after either direction of authority change, without sharing mutable construction state.");
        audience.RulingHouseHall=false;
        Check(!CampBlueprints.Complete(audience),"Changing hall form invalidates cached construction geometry rather than preserving the prior high roof.");
        Console.WriteLine("PASS "+checks+" joined dwelling geometry/material checks");
    }
}
