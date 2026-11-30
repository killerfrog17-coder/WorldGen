using WorldGen.Core;
using WorldGen.Serialization;

static class LaterDwellingTests
{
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
        Check(CampBlueprints.Complete(audience)&&parts.Any(p=>p.Name=="Private council chamber partition")&&parts.Count(p=>p.Name=="Audience dais timber")==7&&parts.Count(p=>p.Name=="High-seat back post")==2&&parts.Select(p=>p.Key).Distinct().Count()==parts.Count,"The separated rear chambers, low dais and high seat are finite supplied/worked ordinary construction parts.");
        Check(parts.Where(p=>p.Name=="Audience dais timber").All(p=>p.Points.All(q=>Math.Abs(q.X)<=2.25&&q.Z>=-4.85&&q.Z<=-3.4))&&audience.Footprint.Contains(3,-4)&&audience.Footprint.Contains(0,-5.6)&&PermanentDwellings.Entrance(audience).Z==8,"The dais leaves side aisles and the rear screen passage clear, with the ordinary entrance at the front.");
        var reloaded=WorldJson.Read<CampBlueprint>(WorldJson.Write(audience));
        Check(reloaded.RulingHouseHall&&WorldJson.Write(CampBlueprints.Components(reloaded))==WorldJson.Write(parts)&&WorldJson.Write(HumanCampLayout.CivicHallPlan(site,42).Footprint)==WorldJson.Write(reloaded.Footprint),"Copied/saved and freshly projected capital plans retain exactly the same near/far outline and complete component geometry.");
        Check(CampBlueprints.Name(audience)=="Ruling-house audience hall"&&CampBlueprints.Name(assembly)=="Public assembly hall","Inspection distinguishes the authority building from an ordinary house or shared assembly hall.");
        audience.RulingHouseHall=false;
        Check(!CampBlueprints.Complete(audience),"Changing hall form invalidates cached construction geometry rather than preserving the prior high roof.");
        Console.WriteLine("PASS "+checks+" joined dwelling geometry/material checks");
    }
}
