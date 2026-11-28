using System;
using System.Linq;
using WorldGen.Core;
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
  Console.WriteLine("PASS "+checks+" permanent dwelling, material work and concave floor/roof checks");
 }
}
