using WorldGen.Core;

static class ExcavatedDwellingTests
{
    public static void Run()
    {
        int checks=0;void Check(bool condition,string message){if(!condition)throw new Exception(message);checks++;}
        var plan=CampBlueprints.Create(CampDesign.SunkenHouse,4,4,CampCover.Reed,layoutSeed:17);plan.FloorHeights=new double[9];
        var parts=CampBlueprints.Components(plan);var earth=parts.Single(p=>p.Key=="house-earth");var ramp=PermanentDwellings.EntranceRamp(plan);
        Check(!PermanentDwellings.GroundPrepared(plan),"An unworked plan does not open terrain");
        CampBlueprints.Work(plan,earth.Key,earth.Seconds);Check(PermanentDwellings.GroundPrepared(plan),"Actual completed earthwork admits the opening");
        Check(Math.Abs(ramp.Min(v=>v.Y)-PermanentDwellings.Floor(plan))<1e-8&&ramp.Max(v=>v.Y)>0,"The entry ramp joins the excavated floor to outdoor ground");
        Check(V.Cross(ramp[1]-ramp[0],ramp[2]-ramp[0]).Y>0,"The ramp faces upward");
        foreach(var v in ramp)Check(earth.Points.Any(p=>(p-v).Length<1e-6),"Ramp geometry completes with the floor excavation");
        var door=PermanentDwellings.Entrance(plan);var outward=PermanentDwellings.EntranceOutward(plan);
        Check(!plan.Footprint.Contains(door.X+outward.X,door.Z+outward.Z),"Entry ramp extends outside the actual polygon");
        int edge=PermanentDwellings.EntranceEdge(plan);var vertices=plan.Footprint.Vertices;double opening=Math.Min(1.05,(vertices[(edge+1)%vertices.Length]-vertices[edge]).Length*.8);
        Check(opening-.075>.55,"The smallest generated sunken dwelling has player body clearance between doorway posts");
        foreach(var post in parts.Where(c=>c.Kind==CampPartKind.Post))
        {var p=post.Points[0];Check(Math.Sqrt(Math.Pow(p.X-door.X,2)+Math.Pow(p.Z-door.Z,2))>.2,"No central doorway post blocks entry");}
        var wide=CampBlueprints.Create(CampDesign.FreeformHouse,16,16,CampCover.Bark);wide.FloorHeights=new double[9];
        var timbers=CampBlueprints.Components(wide).Where(c=>c.Kind==CampPartKind.Rib||c.Kind==CampPartKind.Beam||c.Kind==CampPartKind.Post).ToArray();
        Check(timbers.All(c=>c.LengthM<=4.5),"Large drawn dwellings split long timbers and support their joints");
        Check(timbers.Count(c=>c.Kind==CampPartKind.Post)>wide.Footprint.Vertices.Length,"Long roof timbers receive actual intermediate supports");
        wide.FloorHeights=new[]{-.5,-.3,-.1,-.2,0,.2,.1,.3,.5};var raised=CampBlueprints.Components(wide).Single(c=>c.Key=="house-earth");var raisedRamp=PermanentDwellings.EntranceRamp(wide);
        Check(PermanentDwellings.Excavation(wide)==0&&raisedRamp.Any(v=>Math.Abs(v.Y-PermanentDwellings.Floor(wide))<1e-8),"A nonsunken slope-fitted house has a ramp meeting its raised floor");
        foreach(var v in raisedRamp)Check(raised.Points.Any(p=>(p-v).Length<1e-6),"Raised-floor ramp and banks are material-backed earthwork geometry");
        Console.WriteLine("PASS "+checks+" excavated floor, entry ramp, doorway clearance and timber span checks");
    }
}
