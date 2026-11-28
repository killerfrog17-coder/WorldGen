using System.Text.Json;
using WorldGen.Core;
using WorldGen.Presentation;
using WorldGen.Serialization;

static class CaveSystemTests
{
    public static void Run(Action<bool,string> check)
    {
        const double radius=637100;
        V origin=new V(.7,.2,.68).Unit,east=V.Cross(new V(0,0,1),origin).Unit;
        double X(V p)=>V.Dot(p-origin,east)*radius;
        LocalTerrainSample Hill(V p)=>new LocalTerrainSample{ElevationM=100+X(p),WaterSurfaceM=double.NaN,WaterMaskM=-1,
            Ground=new GroundProfile{Bedrock=RockFamily.Limestone,RockMixB=new V(1,0,0)}};
        bool Describe(Func<V,LocalTerrainSample> ground,out LocalCaveSystem cave)
        {
            bool ok=LocalCaveSystems.TryDescribe(0x8123456789abcdefUL,origin,radius,9127,ground,default,out var value);
            cave=value;return ok;
        }
        check(Describe(Hill,out var cave),"A dry exposed limestone hillside admits a covered upper cave.");
        check(cave!=null&&cave.Sections.Length==4&&cave.Sections.Count(s=>s.Room)==1,"The natural system has modest connected passages and one enlarged chamber.");
        check(cave.EntranceFloorM>cave.DrainageLevelM+3&&cave.MinimumCoverM>=2.5,"Dry floor lies above the local drainage estimate and interior roofs retain measured cover.");
        check(Describe(Hill,out var repeat)&&repeat.Id==cave.Id&&repeat.HeadingDeg==cave.HeadingDeg&&repeat.Sections.Zip(cave.Sections).All(p=>p.First.Start.X==p.Second.Start.X&&p.First.EndFloorM==p.Second.EndFloorM),"Repeated reconstruction preserves global anchors and exact geometry.");
        var session=new PlaySession{HasPlayer=true,PlayerPosition=origin,CaveSystemId=cave.Id,CaveEntrancePosition=cave.Entrance,CaveEyeElevationM=-55.7,HeightAboveGround=0};session.Validate();
        var loaded=WorldJson.Read<PlaySession>(WorldJson.Write(session));loaded.Validate();
        check(loaded.CaveSystemId==session.CaveSystemId&&loaded.CaveEyeElevationM==session.CaveEyeElevationM,"Current saves retain a signed absolute underground eye elevation independently of surface clearance.");
        var bed=new CampObject{Kind=CampKind.Bedding,Position=origin,CaveSystemId=cave.Id,CaveFloorElevationM=-57.35};bed.Materials.Add(new Possession{Id="cave-test-bedding-grass",Kind=PossessionKind.DryGrass,Position=origin});
        var loose=new Possession{Id="cave-test-loose",Kind=PossessionKind.SmallRock,Position=origin,CaveSystemId=cave.Id,CaveFloorElevationM=-57.35};session.Camp.Objects.Add(bed);session.Inventory.Items.Add(loose);
        var localSave=WorldJson.Read<PlaySession>(WorldJson.Write(session.Copy()));localSave.Validate();
        check(localSave.Camp.Objects.Single().CaveSystemId==cave.Id&&localSave.Camp.Objects.Single().CaveFloorElevationM==-57.35,"Copied and saved bedding retains its own underground floor independently of the current player space.");
        check(localSave.Inventory.Find(loose.Id).CaveSystemId==cave.Id&&localSave.Inventory.Find(loose.Id).CaveFloorElevationM==-57.35,"Copied and saved loose stock retains its own underground floor.");
        foreach(var section in cave.Sections)
        {
            check(section.WidthAt(.5)<9&&section.HeightAt(.5)<5&&section.WidthM>=2.5,"Natural chambers and passages remain modest rather than fantasy halls.");
            foreach(int link in section.Links)check(cave.Sections[link].Links.Contains(section.Id),"Section portals are reciprocal.");
            for(int k=0;k<=4;k++)
            {
                double t=k/4d;V at=section.Center(t);
                check(section.TryFloor(at,radius,out double floor,out double roof)&&Math.Abs(floor-section.FloorAt(t))<.003&&roof-floor>2,"Shared section support agrees with its generated central floor and ceiling.");
                check(section.Profile(t,section.WidthAt(t)*.49,out double sideFloor,out double sideRoof)&&sideFloor>=floor&&sideRoof>sideFloor,"Margins rise into covered walls without reversing floor and ceiling.");
            }
        }
        for(int i=0;i<cave.Sections.Length-1;i++)
        {
            var a=cave.Sections[i];var b=cave.Sections[i+1];
            check((a.End-b.Start).Length<1e-8&&a.EndFloorM==b.StartFloorM&&a.WidthAt(1)==b.WidthAt(0)&&a.HeightAt(1)==b.HeightAt(0)&&(a.EndRight-b.StartRight).Length<1e-8,"Adjacent spans share exact portal centre, floor, frame and profile.");
        }
        LocalTerrainSample Granite(V p){var s=Hill(p);s.Ground.RockMixB=new V();s.Ground.Bedrock=RockFamily.Granite;return s;}
        check(!Describe(Granite,out _),"Granite cannot acquire a limestone solution cave.");
        LocalTerrainSample Flat(V p){var s=Hill(p);s.ElevationM=100;return s;}
        check(!Describe(Flat,out _),"Flat limestone does not receive an invented exposed hillside mouth.");
        LocalTerrainSample Wet(V p){var s=Hill(p);s.WaterSurfaceM=200;s.WaterMaskM=1;return s;}
        check(!Describe(Wet,out _),"Submerged entrances are rejected.");
        LocalTerrainSample FloodedInside(V p){var s=Hill(p);if(X(p)>15){s.WaterSurfaceM=104;s.WaterMaskM=1;}return s;}
        check(!Describe(FloodedInside,out _),"A water surface intersecting the interior cannot silently become a dry passage.");
        LocalTerrainSample ThinCover(V p){var s=Hill(p);if(X(p)>20)s.ElevationM=102;return s;}
        check(!Describe(ThinCover,out _),"An interior roof breaking back through a hillside is rejected.");
        int calls=0;using var cancel=new CancellationTokenSource();cancel.Cancel();
        try{LocalCaveSystems.TryDescribe(1,origin,radius,9127,p=>{calls++;return Hill(p);},cancel.Token,out _);check(false,"Cancelled survey must throw.");}
        catch(OperationCanceledException){check(calls==0,"Cancellation stops before terrain probes.");}
    }

    // Optional bounded actual-world scout; coordinator invokes after its own build.
    // No history simulation, edits, forced cave admission or production cache.
    public static void Scout(string input,string output)
    {
        var world=WorldFile.ReadFile(input);
        var terrain=LocalTerrainDerivationCache.Create(world,horizontalScale:.1);
        var caves=new LocalCaveSystems(world,terrain);
        var seeds=terrain.Amplification.Canyons.Reaches.OrderByDescending(r=>r.Relief).Take(32)
            .Select(r=>(r.A+r.B).Unit).ToArray();
        int regions=0;LocalCaveSystem found=null;
        foreach(V seed in seeds)
        {
            regions++;
            var systems=caves.Survey(seed,4000);
            if(systems.Length>0){found=systems[0];break;}
        }
        if(found==null)throw new Exception("No naturally admitted cave among "+regions+" bounded canyon regions; report rather than force admission.");
        var replay=caves.Survey(found.Entrance,200).Single(c=>c.Id==found.Id);
        if(replay.EntranceFloorM!=found.EntranceFloorM||replay.Sections.Zip(found.Sections).Any(p=>p.First.EndFloorM!=p.Second.EndFloorM||p.First.Start.X!=p.Second.Start.X))throw new Exception("Overlapping survey changed cave identity or geometry.");
        TerrainMapViewport.Degrees(found.Entrance,out double latitude,out double longitude);
        Directory.CreateDirectory(output);
        object Point(V p)=>new[]{p.X,p.Y,p.Z};
        var payload=new{version=LocalCaveSystems.Version,input,latitude,longitude,worldSeed=world.Recipe.Seed,horizontalScale=.1,
            effectiveRadiusM=terrain.RadiusM*.1,regions,found.Id,entrance=Point(found.Entrance),found.EntranceFloorM,found.HeadingDeg,found.DrainageLevelM,found.MinimumCoverM,
            sections=found.Sections.Select(s=>new{s.Id,start=Point(s.Start),end=Point(s.End),startRight=Point(s.StartRight),endRight=Point(s.EndRight),s.StartFloorM,s.EndFloorM,s.WidthM,s.HeightM,s.AsymmetryM,s.Room,s.Links})};
        File.WriteAllText(Path.Combine(output,"cave-site.json"),JsonSerializer.Serialize(payload,new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Natural cave "+found.Id+" at "+latitude.ToString("R")+","+longitude.ToString("R")+" floor "+found.EntranceFloorM.ToString("R")+" cover "+found.MinimumCoverM.ToString("R")+" regions "+regions);
    }
}
