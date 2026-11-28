using WorldGen.Core;

static class NeolithicConstructionTests
{
    public static void Run()
    {
        int checks=0;void Check(bool ok,string why){if(!ok)throw new Exception(why);checks++;}
        void Near(double a,double b,string why)=>Check(Math.Abs(a-b)<1e-8,why);
        var at=new V(1,0,0);var green=PortableTechnology.Create(PossessionKind.UnfiredMudBrick,at);var daily=green.Copy();double mass=green.MassKg;
        NeolithicConstruction.Dry(green,NeolithicConstruction.DrySeconds,0,0);
        for(int i=0;i<4;i++)NeolithicConstruction.Dry(daily,NeolithicConstruction.DrySeconds/4,0,0);
        Check(green.Kind==PossessionKind.DriedMudBrick&&green.Dried,"Actual elapsed dry time produces a sun-dried brick");Near(green.MassKg,mass*.88,"Drying removes only modelled water mass");Near(green.MassKg,daily.MassKg,"Analytic drying is partition invariant");
        var wet=PortableTechnology.Create(PossessionKind.UnfiredMudBrick,at);NeolithicConstruction.Dry(wet,1e8,2,.8);Check(NeolithicConstruction.Green(wet)&&wet.DryingSeconds==0,"Rain prevents exposed bricks from drying");
        var clay=PortableTechnology.Create(PossessionKind.RawClay,at);var straw=PortableTechnology.Create(PossessionKind.Straw,at);var inventory=new PlayerInventory();inventory.Items.Add(clay);inventory.Items.Add(straw);
        var recipe=PortableCrafting.Recipe("mould-mudbrick");
        Check(!PortableCrafting.Plan(inventory,inventory.Items,recipe,clay.Id,out _,out _),"A real wet-brick recipe cannot start without water");
        var water=PortableTechnology.Create(PossessionKind.Waterskin,at);PaleolithicWater.Fill(water,new WaterQuality(LocalWaterKind.River,0,0,0),1);inventory.Items.Add(water);
        Check(PortableCrafting.Plan(inventory,inventory.Items,recipe,clay.Id,out var craft,out string why),"Physical clay, straw and carried water permit brick moulding: "+why);
        var job=PortableCrafting.Start(inventory,craft);var made=PortableCrafting.Advance(inventory,job,10000,new PlaySettings());
        Check(made==clay&&made.Kind==PossessionKind.UnfiredMudBrick&&inventory.Find(clay.Id)==made&&!inventory.Items.Any(p=>p.Kind==PossessionKind.RawClay)&&!inventory.Items.Contains(straw),"Moulding consumes finite real clay and straw");Near(water.WaterLitres,.8,"Brick moulding consumes actual vessel water");Check(made.MassKg<=2.6,"Moulding cannot create more mass than its material and water inputs");
        var timber=CampBlueprints.Create(CampDesign.FreeformHouse,5,5,CampCover.Hide);var old=CampBlueprints.Components(timber);
        Check(old.Any(c=>c.Kind==CampPartKind.Rib)&&!old.Any(c=>c.Kind==CampPartKind.RoofEarth),"Existing timber houses keep their pitched roof components");
        var house=timber.Copy();house.Wall=CampWall.MudBrick;house.FlatRoof=house.RoofEntry=true;house.Footprint=BuildingFootprint.Rectangle(5,5);
        var parts=CampBlueprints.Components(house);var wall=parts.First(c=>c.Kind==CampPartKind.Wall);
        Check(CampBlueprints.Suitable(house,wall,green)&&!CampBlueprints.Suitable(house,wall,wet),"Only actually dried bricks fit a brick wall");
        Check(!CampBlueprints.Suitable(house,wall,PortableTechnology.Create(PossessionKind.WorkedHide,at)),"A hide roof cannot silently supply a brick wall");
        house.Wall=CampWall.Daub;Check(CampBlueprints.Components(house).Any(c=>c.Kind==CampPartKind.Reedwork),"Daub is supported by actual reed lattice");house.Wall=CampWall.MudBrick;
        Check(NeolithicConstruction.TryHatch(house,out var hatch),"A real local hatch fits inside the house");
        var faces=NeolithicConstruction.RoofFaces(house,PermanentDwellings.Floor(house)+2.2);double area=0;
        var hatchBounds=hatch.Bounds;var inset=BuildingFootprint.Rectangle(1.0498,1.3498).Transformed((hatchBounds.minX+hatchBounds.maxX)*.5,(hatchBounds.minZ+hatchBounds.maxZ)*.5,0);
        for(int i=0;i<faces.Length;i+=4)
        {
            area+=V.Cross(faces[i+1]-faces[i],faces[i+2]-faces[i]).Length*.5;
            var triangle=BuildingFootprint.Polygon(new V(faces[i].X,0,faces[i].Z),new V(faces[i+1].X,0,faces[i+1].Z),new V(faces[i+2].X,0,faces[i+2].Z));Check(!triangle.Overlaps(inset),"No actual roof triangle intersects the open hatch");
        }
        Near(area,house.Footprint.Area-hatch.Area,"Rendered/collision triangles remove exactly the hatch area");
        foreach(bool inside in new[]{false,true}){var route=NeolithicConstruction.LadderRoute(house,inside);Check(route.Length==3&&route[1].Y>route[0].Y+1.5&&house.Footprint.Contains(route[2].X,route[2].Z),"Both actual ladders reach supported roof landings");}
        for(int door=0;door<4;door++)
        {
            var rotated=CampBlueprints.Create(CampDesign.FreeformHouse,5,5);rotated.Footprint=BuildingFootprint.Rectangle(5,5);rotated.FlatRoof=rotated.RoofEntry=true;rotated.DoorEdge=door;
            var route=NeolithicConstruction.LadderRoute(rotated,true);
            Check(route.Length==3&&new[]{-.24,0,.24}.All(dx=>new[]{-.24,0,.24}.All(dz=>rotated.Footprint.Contains(route[2].X+dx,route[2].Z+dz))),"Interior hatch ladder has a supported body-width landing for every doorway orientation");
        }
        Check(parts.Where(c=>c.Kind==CampPartKind.Post||c.Kind==CampPartKind.Beam||c.Kind==CampPartKind.Rib).All(c=>c.LengthM<=4.5),"All structural members fit actual portable timber limits");
        Check(parts.Where(c=>c.Name=="Primary earth-roof beam").All(c=>c.WidthM>=.14&&c.LengthM<=3)&&parts.Any(c=>c.Name=="Closely spaced roof joist"),"Heavy packed-earth roof uses substantial short primary beams and close secondary joists");
        void Complete(CampBlueprint p)
        {HumanCampLayout.FitShelter(new CampObject{Kind=CampKind.Blueprint,Position=at,Blueprint=p},new double[9]);}
        var cached=timber.Copy();Complete(cached);Check(CampBlueprints.Stage(cached)==4,"Completed original house primes component query");cached.Wall=CampWall.MudBrick;Check(CampBlueprints.Stage(cached)<4,"Changing wall material invalidates cached material requirements");
        cached=timber.Copy();Complete(cached);Check(CampBlueprints.Stage(cached)==4,"Second original house primes component query");cached.FlatRoof=true;Check(CampBlueprints.Stage(cached)<4,"Changing roof structure invalidates cached framing");
        Complete(cached);Check(CampBlueprints.Stage(cached)==4,"Completed flat roof primes component query");cached.RoofEntry=true;Check(CampBlueprints.Stage(cached)<4,"Opening a hatch invalidates cached roof and ladder requirements");
        house.Footprint=BuildingFootprint.Polygon(new V(-3,0,-3),new V(3,0,-3),new V(3,0,-1),new V(0,0,-1),new V(0,0,3),new V(-3,0,3));house.WidthM=house.DepthM=6;
        var concave=NeolithicConstruction.RoofFaces(house,2.2);double concaveArea=0;for(int i=0;i<concave.Length;i+=4)concaveArea+=V.Cross(concave[i+1]-concave[i],concave[i+2]-concave[i]).Length*.5;
        Check(NeolithicConstruction.TryHatch(house,out hatch),"Concave free polygon retains a viable hatch");Near(concaveArea,house.Footprint.Area-hatch.Area,"A concave roof keeps both the notch and real hatch empty");
        Console.WriteLine("Neolithic construction checks passed: "+checks);
    }
}
