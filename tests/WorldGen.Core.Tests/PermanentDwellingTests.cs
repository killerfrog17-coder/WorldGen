using System;
using System.Linq;
using WorldGen.Core;
using WorldGen.Serialization;
public static class PermanentDwellingTests
{
 public static void Run()
 {
  int checks=0;void Check(bool condition,string message){checks++;if(!condition)throw new Exception(message);}
  foreach(var design in new[]{CampDesign.TimberRoundhouse,CampDesign.TimberOvalHouse,CampDesign.SunkenHouse,CampDesign.FreeformHouse})
  {
   var plan=CampBlueprints.Create(design,5,6,CampCover.Reed,layoutSeed:17);Check(plan.Footprint.Area>12,"Dwelling needs usable floor area");Check(!CampBlueprints.Complete(plan),"Unsupplied house cannot be complete");
   var earth=CampBlueprints.Components(plan).First(c=>c.Key=="house-earth");Check(CampBlueprints.HasMaterial(plan,earth),"Earthwork uses local ground");Check(CampBlueprints.Work(plan,earth.Key,earth.Seconds)>0,"Player can prepare ground without a fake pole");
   var house=new CampObject{Kind=CampKind.Blueprint,Blueprint=plan};HumanCampLayout.FitShelter(house,new double[9]);Check(CampBlueprints.Complete(plan),"Material-backed houses finish all component kinds");
   Check(CampBlueprints.SleepingPlaces(plan)>4,"Capacity follows usable area");Check(CampBlueprints.Protection(plan,0,0,0,1).Rain>.8,"Complete house provides shelter");Check(CampBlueprints.Protection(plan,10,10,0,1).Rain==0,"Outside polygon is not sheltered");
   var entrance=CampBlueprints.Entrance(plan);Check(plan.Footprint.Contains(entrance.X,entrance.Z),"Door is on boundary");var copy=plan.Copy();copy.Footprint.Vertices[0]+=new V(.1,0,0);Check(!copy.Footprint.Vertices[0].Equals(plan.Footprint.Vertices[0]),"Plans deep-copy");
  }
  var concave=CampBlueprints.Create(CampDesign.FreeformHouse,8,8,CampCover.Bark);concave.Footprint=BuildingFootprint.Polygon(new V(-4,0,-4),new V(4,0,-4),new V(4,0,-1),new V(-1,0,-1),new V(-1,0,4),new V(-4,0,4));
  HumanCampLayout.FitShelter(new CampObject{Kind=CampKind.Blueprint,Blueprint=concave},new double[9]);Check(CampBlueprints.Protection(concave,2,2,0,1).Rain==0,"Empty L notch is outside");Check(CampBlueprints.Protection(concave,-2,2,0,1).Rain>.8,"L wing is sheltered");
  double area=0;var floor=CampBlueprints.Components(concave).First(c=>c.Kind==CampPartKind.Floor);for(int i=0;i<floor.Points.Length;i+=4){var a=floor.Points[i];var b=floor.Points[i+1];var c=floor.Points[i+2];area+=V.Cross(b-a,c-a).Length*.5;var center=(a+b+c)/3;Check(concave.Footprint.Contains(center.X,center.Z),"Floor must not bridge notch");}Check(Math.Abs(area-concave.Footprint.Area)<.00001,"Floor area equals polygon area");
  foreach(var component in CampBlueprints.Components(concave).Where(c=>c.Kind==CampPartKind.Cover))for(int i=0;i<component.Points.Length;i+=4){var center=(component.Points[i]+component.Points[i+1]+component.Points[i+2])/3;Check(concave.Footprint.Contains(center.X,center.Z),"Roof preserves concavity");}
  var timberPlan=CampBlueprints.Create(CampDesign.TimberRoundhouse,5,5);var post=CampBlueprints.Components(timberPlan).First(c=>c.Kind==CampPartKind.Post);
  var sapling=new ScatterInstance{Id=731,Kind=ScatterKind.GeneratedTree,Variant=0,Position=new V(1,0,0),HeightM=6,WidthM=6};var pole=PermanentDwellings.SaplingPole(sapling,post);
  Check(pole!=null&&CampBlueprints.Suitable(timberPlan,post,pole),"An actual substantial sapling can supply a structural post that thin fallen sticks cannot");
  Check(pole.NaturalId==sapling.Id&&pole.HeightM< sapling.HeightM&&pole.MassKg>1&&pole.MassKg<24,"Structural timber preserves its finite physical tree source and carryable material dimensions");
  sapling.WidthM=.1;Check(PermanentDwellings.SaplingPole(sapling,post)==null,"A slender shoot cannot produce a thicker post");
  sapling.WidthM=6;sapling.HeightM=30;Check(PermanentDwellings.SaplingPole(sapling,post)==null,"This local sapling task does not instantly harvest a mature forest giant");
  foreach(var design in new[]{CampDesign.TimberRoundhouse,CampDesign.TimberOvalHouse,CampDesign.SunkenHouse,CampDesign.FreeformHouse})
  {
   var plan=CampBlueprints.Create(design,5,6,CampCover.Hide,layoutSeed:39);Check(!plan.StoneFootings,"Stone supports are an optional variation");
   var home=new CampObject{Kind=CampKind.Blueprint,Position=new V(1,0,0),Blueprint=plan};HumanCampLayout.FitShelter(home,new double[9]);
   var original=CampBlueprints.Components(plan).ToArray();var materialIds=plan.Parts.SelectMany(p=>p.Materials).Select(p=>p.Id).ToArray();
   Check(CampBlueprints.Complete(plan),"Completed dwelling seeds the normal geometry query cache");plan.StoneFootings=true;plan.Revision++;
   Check(!CampBlueprints.Complete(plan)&&CampBlueprints.Stage(plan)==0,"Adding unsupplied footings invalidates cached completion and stage");
   var updated=CampBlueprints.Components(plan);var footings=updated.Where(p=>p.Kind==CampPartKind.Stonework).ToArray();
   Check(footings.Length>4&&footings.All(p=>p.Key.StartsWith("house-stone-footing-")&&p.LengthM>0&&p.LengthM<=.5&&p.Kg>0&&p.Seconds>0),"Low supports require actual rubble and laying work around the outline");
   Check(original.All(p=>updated.Any(c=>c.Key==p.Key&&c.Kind==p.Kind&&c.Stage==p.Stage&&c.Kg==p.Kg&&c.Seconds==p.Seconds&&c.Points.SequenceEqual(p.Points))),"A later support variation preserves every existing component key and material/geometry contract");
   int doorway=PermanentDwellings.EntranceEdge(plan);var vertices=plan.Footprint.Vertices;var door=PermanentDwellings.Entrance(plan);double opening=Math.Min(1.05,(vertices[(doorway+1)%vertices.Length]-vertices[doorway]).Length*.8);
   foreach(var footing in footings)
   {
    var a=footing.Points[0];var b=footing.Points[1];var along=b-a;double fraction=Math.Max(0,Math.Min(1,((door.X-a.X)*along.X+(door.Z-a.Z)*along.Z)/(along.X*along.X+along.Z*along.Z)));var nearest=a+along*fraction;
    Check(Math.Sqrt(Math.Pow(nearest.X-door.X,2)+Math.Pow(nearest.Z-door.Z,2))+1e-8>=opening*.5,"Rubble perimeter leaves the same usable entrance gap");
    var inventory=new PlayerInventory();var rock=new Possession{Id="footing-rock-"+Guid.NewGuid().ToString("N"),Kind=PossessionKind.LargeRock,Position=home.Position,MassKg=footing.Kg+.2,WidthM=.4,HeightM=.3,DepthM=.3};inventory.Items.Add(rock);
    double before=inventory.Items.Sum(p=>p.MassKg);Check(CampBlueprints.Supply(plan,footing.Key,inventory,rock.Id,false,out _,out _),"Actual loose stones supply a low-wall segment");
    Check(Math.Abs(before-inventory.Items.Sum(p=>p.MassKg)-CampBlueprints.Supplied(plan,footing))<1e-8,"Stonework transfers mass from the actual inventory");
    Check(CampBlueprints.Work(plan,footing.Key,footing.Seconds)>0,"Supplied stones still require laying work");
   }
   Check(CampBlueprints.Complete(plan)&&materialIds.All(id=>plan.Parts.SelectMany(p=>p.Materials).Any(p=>p.Id==id)),"Completed stone retrofit retains all original hide, wood and binding identities");
   Check(plan.Copy().StoneFootings,"Copied dwelling keeps its optional supports");var saved=WorldJson.Read<CampState>(WorldJson.Write(new CampState{Objects={home}}));saved.Validate();
   Check(saved.Objects[0].Blueprint.StoneFootings&&CampBlueprints.Complete(saved.Objects[0].Blueprint),"Current save/load retains supplied rubble supports and finished dwelling");
  }
  Console.WriteLine("PASS "+checks+" permanent dwelling, material work and concave floor/roof checks");
 }
}
