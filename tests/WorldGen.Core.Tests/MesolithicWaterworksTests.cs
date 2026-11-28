using WorldGen.Core;
using WorldGen.Serialization;

static class MesolithicWaterworksTests
{
    public static void Run()
    {
        int checks=0;void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
        var at=new V(1,0,0);var plan=CampBlueprints.Create(CampDesign.DugoutCanoe,.9,4);var boat=new CampObject{Kind=CampKind.Blueprint,Position=at,Blueprint=plan};
        var parts=CampBlueprints.Components(plan);Check(parts.Count==1&&parts[0].Kind==CampPartKind.Hull,"A dugout requires one substantial timber rather than a raft assembled from thin sticks");
        var hull=parts[0];var log=WoodCrafting.Branch(new ScatterInstance{Kind=ScatterKind.Branch,Position=at,WidthM=4.3,HeightM=.95});log.Id="source-river-timber";log.AppearanceSpecies="River timber";
        var thin=log.Copy();thin.WidthM=thin.DepthM=.06;
        Check(!MesolithicWaterworks.SuitableHull(plan,hull,thin),"A small branch cannot substitute for a hull-width log");
        var rotten=log.Copy();rotten.WoodSoundness=.3;
        Check(!MesolithicWaterworks.SuitableHull(plan,hull,rotten),"A rotten log is unsuitable for a carved hull");
        var inventory=new PlayerInventory{Items={log}};double originalMass=log.MassKg;
        Check(CampBlueprints.Supply(plan,hull.Key,inventory,log.Id,true,out var offcut,out var reason),"A real sound log supplies the hull: "+reason);
        Check(!PrimitiveWatercraft.Seaworthy(boat,80),"A supplied but uncarved log is not a seaworthy canoe");
        CampBlueprints.Work(plan,hull.Key,hull.Seconds*.5);double halfwayMass=boat.MassKg;
        Check(!CampBlueprints.Complete(plan)&&halfwayMass>MesolithicWaterworks.RetainedHullMass(plan),"Incomplete hull work retains its physical log and cannot launch early");
        CampBlueprints.Work(plan,hull.Key,hull.Seconds);
        Check(CampBlueprints.Complete(plan)&&Math.Abs(boat.MassKg-MesolithicWaterworks.RetainedHullMass(plan))<1e-7,"Completed hollowing removes carved waste before buoyancy is calculated");
        double finishedMass=boat.MassKg;MesolithicWaterworks.FinishHull(plan);
        Check(boat.MassKg==finishedMass&&boat.MassKg+(offcut?.MassKg??0)<originalMass,"Finishing is idempotent and cannot add mass or repeatedly discard the surviving hull");
        Check(plan.Parts[0].Materials[0].Id=="source-river-timber"&&plan.Parts[0].Materials[0].AppearanceSpecies=="River timber","The carved hull retains the supplied timber's identity and provenance");
        Check(PrimitiveWatercraft.Boat(boat)&&PrimitiveWatercraft.Seaworthy(boat,100)&&!PrimitiveWatercraft.Seaworthy(boat,10000),"An actual finished canoe uses finite existing boat buoyancy and load checks");
        Check(PrimitiveWatercraft.Step(boat,.1,1,0,0,0,false).Length==0&&PrimitiveWatercraft.Step(boat,.1,1,0,0,0,true).Z>0,"Existing paddle ownership governs canoe propulsion");
        var quads=MesolithicWaterworks.HullQuads(plan);
        Check(quads.Length>100&&quads.Length%4==0&&quads.All(p=>double.IsFinite(p.X)&&double.IsFinite(p.Y)&&double.IsFinite(p.Z)),"The open carved hull has finite inner, outer, rim and end surfaces");
        Check(quads.Any(p=>p.Y<.1)&&quads.Any(p=>p.Y>.45),"Hull geometry includes the low exterior and visible gunwales");
        var weirPlan=CampBlueprints.Create(CampDesign.FishWeir,4,2.5);var weir=new CampObject{Kind=CampKind.Blueprint,Position=at,Blueprint=weirPlan};var materials=new PlayerInventory();
        var weirParts=CampBlueprints.Components(weirPlan);
        Check(weirParts.Any(p=>p.Kind==CampPartKind.Post)&&weirParts.Any(p=>p.Kind==CampPartKind.Reedwork)&&weirParts.Any(p=>p.Kind==CampPartKind.Binding),"A fish weir has actual stakes, woven reed guides and lashings");
        foreach(var part in weirParts)
        {
            var item=part.Kind==CampPartKind.Post?WoodCrafting.Branch(new ScatterInstance{Kind=ScatterKind.Branch,Position=at,WidthM=part.LengthM,HeightM=part.WidthM*1.1}):PortableTechnology.Create(part.Kind==CampPartKind.Binding?PossessionKind.Cordage:PossessionKind.ReedBundle,at);
            item.Id="weir-material-"+part.Key;if(part.Kg>0)item.MassKg=part.Kg;materials.Items.Add(item);
            Check(CampBlueprints.Supply(weirPlan,part.Key,materials,item.Id,true,out _,out reason),"Existing material supply supports "+part.Name+": "+reason);CampBlueprints.Work(weirPlan,part.Key,part.Seconds);
        }
        Check(CampBlueprints.Complete(weirPlan)&&materials.Items.Count==0&&weir.MassKg>5,"A finished weir retains its real construction contributions");
        var existingWeir=weir.Copy();HumanCampLayout.FitShelter(existingWeir,new double[9]);
        Check(CampBlueprints.Components(existingWeir.Blueprint).All(p=>CampBlueprints.State(existingWeir.Blueprint,p).Materials.All(m=>CampBlueprints.Suitable(existingWeir.Blueprint,p,m))),"Retrospectively generated weirs use the same suitable stakes, reedwork and bindings as player construction");
        Check(MesolithicWaterworks.WeirWater(LocalWaterKind.River,.4)&&MesolithicWaterworks.WeirWater(LocalWaterKind.Lake,.4),"Shallow river and lake margins admit the weir");
        Check(!MesolithicWaterworks.WeirWater(LocalWaterKind.Ocean,.4)&&!MesolithicWaterworks.WeirWater(LocalWaterKind.None,.4)&&!MesolithicWaterworks.WeirWater(LocalWaterKind.River,2),"Land, sea and deep water are outside this local weir's placement scope");
        var pocket=MesolithicWaterworks.CatchOffset(weirPlan);
        Check(MesolithicWaterworks.CanIntercept(weirPlan,pocket.X,pocket.Z,1,.4),"An existing small fish inside the real woven pocket can be intercepted");
        Check(!MesolithicWaterworks.CanIntercept(weirPlan,3,0,1,.4)&&!MesolithicWaterworks.CanIntercept(weirPlan,0,0,1,.4)&&!MesolithicWaterworks.CanIntercept(weirPlan,pocket.X,pocket.Z,15,.4),"Remote fish, the open mouth and oversized animals are not automatic catches");
        var session=new PlaySession{Camp=new CampState{Objects={boat,weir}},WatercraftId=boat.Id};session.Validate();
        var loaded=WorldJson.Read<PlaySession>(WorldJson.Write(session));loaded.Validate();
        Check(loaded.Camp.Objects[0].MassKg==boat.MassKg&&loaded.Camp.Objects[0].Blueprint.Parts[0].Materials[0].Id=="source-river-timber"&&CampBlueprints.Complete(loaded.Camp.Objects[1].Blueprint),"Current-version save/load retains the carved source hull and constructed fish weir");
        Console.WriteLine("Mesolithic waterworks checks PASS: "+checks);
    }
}
