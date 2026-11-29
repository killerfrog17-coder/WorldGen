using WorldGen.Core;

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
        Console.WriteLine("PASS "+checks+" joined dwelling geometry/material checks");
    }
}
