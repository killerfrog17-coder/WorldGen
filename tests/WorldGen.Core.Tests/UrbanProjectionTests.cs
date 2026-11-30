using System.Text.Json;
using WorldGen.Core;
using WorldGen.Serialization;
using WorldGen.Presentation;

static class UrbanProjectionTests
{
    public static void Run(Action<bool,string> check)
    {
        var originalChart=new LocalTerrainFrame(new V(1,0,0),6371000,650,.1);var town=originalChart.Position(12000,0);var footingEdge=originalChart.Position(11989,11);var townChart=new LocalTerrainFrame(town,6371000,650,.1);
        check(originalChart.SurfaceY(footingEdge,652.6)-originalChart.SurfaceY(town,650)>2.7&&new[]{originalChart,townChart}.All(chart=>Math.Abs(chart.ElevationFromSurfaceY(footingEdge,chart.SurfaceY(footingEdge,652.6))-chart.ElevationFromSurfaceY(town,chart.SurfaceY(town,650))-2.6)<1e-7),"The same supported 2.6m footing retains its radial spread in near and 12km-shifted charts even when raw frame-Y exceeds 2.7m.");
        var district=new ForagerDistrict{Productivity=900,CropSuitability=Enumerable.Repeat(.8,6).ToArray(),HerdOpportunity=.8};
        var cohort=new ForagerCohort{Id=7,FoodSecurity=.95,Connectivity=.8,Use=Enumerable.Repeat(1d,ForagerTechnology.Count).ToArray()};
        var culture=new ForagerCulture{Residence=ForagerResidence.SettledVillage,ChildcareCooperation=.8};
        double target=Prehistory.SettledCommunityTarget(42,district,cohort,culture);
        check(target>600,"A supported medieval production package can concentrate population into towns and cities.");
        foreach(double population in new[]{20000.75,100000.25,1000000.5})
        {
            int count=Prehistory.SettledCommunityCount(population,target);
            var people=Enumerable.Range(0,count).Select(i=>Prehistory.SettledCommunityPeople(42,cohort.Id,population,count,i,target)).ToArray();
            check(people.Sum()==(int)Math.Floor(population)&&people.All(p=>p>=0),"City and rural communities partition one finite regional population at "+population+" people.");
            check(people.Any(p=>p>600)&&people.Any(p=>p>=35&&p<=250)&&people.Where(p=>p>600).Sum()<=population*.2,"Major centres coexist with a rural majority rather than replacing every village.");
        }
        cohort.FoodSecurity=.3;
        check(Prehistory.SettledCommunityTarget(42,district,cohort,culture)<=350,"Advanced craft knowledge does not bypass insecure regional food support.");

        var site=new HumanCampSite{Id=91,Design=CampDesign.TimberOvalHouse,Cover=CampCover.Reed,Wall=CampWall.Wattle,PermanentBase=true,ShelterAvailable=true,ShelterWidth=4.8,ShelterDepth=6};
        site.StreetLayout=CityStreetLayout.Prepare(42,site.Id,(x,z)=>new CityStreetGround(100));
        check(site.StreetLayout.Parcels.Length>=2000&&site.StreetLayout.Roads.Length>100,"One bounded street graph provides real permanent frontage addresses for the representative city.");
        check(site.StreetLayout.Parcels.Select(p=>Math.Round(p.Heading/5)).Distinct().Count()>12&&site.StreetLayout.Parcels.Max(p=>p.WidthM)-site.StreetLayout.Parcels.Min(p=>p.WidthM)>=1.5&&site.StreetLayout.Parcels.Select(p=>Math.Round(p.WidthM*4)).Distinct().Count()>3,"Road directions and compact parcel widths retain real variation of at least1.5m across more than three quarter-metre bins.");
        var repeat=CityStreetLayout.Prepare(42,site.Id,(x,z)=>new CityStreetGround(100));
        check(site.StreetLayout.Parcels.Select(p=>(p.SourceId,p.Offset.X,p.Offset.Z,p.Heading)).SequenceEqual(repeat.Parcels.Select(p=>(p.SourceId,p.Offset.X,p.Offset.Z,p.Heading))),"Permanent frontage addresses repeat exactly without a population, date or member seed.");
        double streetAngle=HumanCampLayout.HouseholdHeading(site,42)*Math.PI/180,streetCos=Math.Cos(streetAngle),streetSin=Math.Sin(streetAngle);
        V StreetCoordinates(V p)=>new V(p.X*streetCos-p.Z*streetSin,0,p.Z*streetCos+p.X*streetSin);
        CityStreetGround Valley(double x,double z)
        {var p=StreetCoordinates(new V(x,0,z));return new CityStreetGround(p.X*.06+Math.Max(0,Math.Abs(p.Z)-55)*.8);}
        var valley=CityStreetLayout.Prepare(42,site.Id,Valley);
        check(valley.Parcels.Length>=48&&valley.Parcels.Any(p=>p.Offset.Length<180),"Real 25m centre controls connect a buildable sloped valley that a 104m public-square interpolant cannot represent.");
        check(valley.Roads.All(r=>Enumerable.Range(0,9).All(i=>Math.Abs(StreetCoordinates(valley.CentreOffset+r.A+(r.B-r.A)*(i/8d)).Z)<=55)),"Fine centre connections retain the actual steep-side road-slope exclusion.");
        CityStreetGround River(double x,double z)
        {var p=StreetCoordinates(new V(x,0,z));return new CityStreetGround(p.X*.03+p.Z*.02,p.Z>=420&&p.Z<=560?2:-1000);}
        var riverside=CityStreetLayout.Prepare(42,site.Id,River);
        check(riverside.Roads.All(r=>Enumerable.Range(0,17).All(i=>{double z=StreetCoordinates(riverside.CentreOffset+r.A+(r.B-r.A)*(i/16d)).Z;return z<420||z>560;})),"No-water sentinels cannot dilute a wet control and invent a road across a real river barrier.");
        CityStreetGround Terraces(double x,double z)
        {var p=StreetCoordinates(new V(x,0,z));double a=Math.Max(0,Math.Abs(p.Z)-80),level=Math.Floor(a/120);return new CityStreetGround(level*18+Math.Min(18,(a-level*120)*.45));}
        var terraces=CityStreetLayout.Prepare(42,site.Id,Terraces,occupiedFootprint:p=>BuildingFootprint.Rectangle(8,10));
        check(terraces.Roads.Any(r=>r.Kind==CityStreetKind.PedestrianPath&&r.WidthM==1.6)&&terraces.Roads.Any(r=>r.Kind==CityStreetKind.Road&&r.WidthM>=3.7),"Canonical steeper connections become narrow pedestrian paths while ordinary roads retain their own grade and width.");
        check(terraces.Parcels.All(p=>{var at=p.Offset+terraces.CentreOffset;double h=Terraces(at.X,at.Z).ElevationM,a=p.Heading*Math.PI/180;return Enumerable.Range(-1,3).All(x=>Enumerable.Range(-1,3).All(z=>{var q=at+new V(x*4*Math.Cos(a)+z*5*Math.Sin(a),0,z*5*Math.Cos(a)-x*4*Math.Sin(a));return Math.Abs(Terraces(q.X,q.Z).ElevationM-h)<=1.8;}));}),"Pedestrian connections retain the actual house nine-point1.8m footing admission on terraces and risers.");
        CityStreetGround Islands(double x,double z)
        {double distance=Math.Sqrt(x*x+z*z);return new CityStreetGround(100,distance>120&&distance<220?2:-1000);}
        var envelope=BuildingFootprint.Rectangle(8,10);
        var islandTimer=System.Diagnostics.Stopwatch.StartNew();
        var outside=CityStreetLayout.Prepare(42,site.Id,Islands,requiredSlots:2000,occupiedFootprint:p=>envelope);
        Console.WriteLine("Connected island centre: "+outside.Parcels.Length+" supported frontages; "+outside.TerrainProbeCount+" probes; "+islandTimer.Elapsed.TotalMilliseconds.ToString("F1")+"ms (.NET diagnostic, not FPS).");
        check(outside.Parcels.Length>=2000&&outside.ComponentCapacities.Length>1&&outside.CentreOffset.Length>220,"A small metadata-centre island does not discard the larger genuinely connected safe frontage component.");
        var reconstructed=CityStreetLayout.Prepare(42,site.Id,Islands,requiredSlots:48,occupiedFootprint:p=>envelope);
        check(outside.Parcels.Select(p=>p.SourceId).SequenceEqual(reconstructed.Parcels.Select(p=>p.SourceId))&&(outside.CentreOffset-reconstructed.CentreOffset).Length==0,"Component choice, public centre and permanent frontage order do not depend on the requested population prefix.");
        V Planet(V origin,V offset,double radius)
        {var east=V.Cross(new V(0,0,1),origin).Unit;var north=V.Cross(origin,east).Unit;double distance=offset.Length;return distance<1e-8?origin:(origin*Math.Cos(distance/radius)+(east*offset.X+north*offset.Z)*(Math.Sin(distance/radius)/distance)).Unit;}
        var planningOrigin=new V(1,0,0);const double playedRadius=637100;var publicOrigin=Planet(planningOrigin,outside.CentreOffset,playedRadius);
        var placed=outside.WithGeographicFrame(planningOrigin,publicOrigin,playedRadius);var rebuilt=reconstructed.WithGeographicFrame(planningOrigin,publicOrigin,playedRadius);
        check(placed.Parcels.Zip(outside.Parcels,(a,b)=>(Planet(publicOrigin,a.Offset,playedRadius)-Planet(planningOrigin,b.Offset+outside.CentreOffset,playedRadius)).Length<4e-9).All(ok=>ok),"Public-centre revalidation rebases the same world parcel positions instead of regenerating streets around a new origin.");
        check(placed.Parcels.Select(p=>(p.SourceId,p.Offset.X,p.Offset.Z,p.Heading)).SequenceEqual(rebuilt.Parcels.Select(p=>(p.SourceId,p.Offset.X,p.Offset.Z,p.Heading))),"Rebuilding from the deterministic metadata planning origin preserves exact near/far parcel identity and geography after reload.");
        CityStreetGround SourceRegion(double x,double z)=>new CityStreetGround(100,available:x>7000&&x<12000&&z>0&&z<6000);
        var regional=CityStreetLayout.PrepareRegional(42,site.Id,SourceRegion,requiredSlots:2000,occupiedFootprint:p=>envelope);
        check(regional.Parcels.Length>=2000&&regional.CentreOffset.X>7000&&regional.Parcels.All(p=>SourceRegion(p.Offset.X+regional.CentreOffset.X,p.Offset.Z+regional.CentreOffset.Z).Available),"Bounded valley selection finds real capacity within its source region instead of publishing a smaller town or crossing a regional boundary.");
        var cold=CityStreetLayout.PrepareRegional(42,site.Id,SourceRegion,requiredSlots:48,occupiedFootprint:p=>envelope,savedCentreMatches:p=>(p-regional.CentreOffset).Length<1e-10);
        check(regional.Parcels.Select(p=>(p.SourceId,p.Offset.X,p.Offset.Z,p.Heading)).SequenceEqual(cold.Parcels.Select(p=>(p.SourceId,p.Offset.X,p.Offset.Z,p.Heading)))&&(regional.CentreOffset-cold.CentreOffset).Length==0,"The existing saved public-centre position reconstructs the same regional candidate and frontage addresses when the requested population changes.");
        ForagerBandSample Page(params int[] slots)=>new ForagerBandSample{Id=71,People=10000,HouseholdSlotCount=2000,Residence=ForagerResidence.SettledVillage,Techniques=Enumerable.Repeat(true,ForagerTechnology.Count).ToArray(),Members=slots.Select(i=>new ForagerPersonSample{Id=1000+i,Household=10000+i,HouseholdSlot=i,AgeYears=30}).ToArray()};
        var a=Page(30,31,32,999);var b=Page(31,32,33,1500);
        check((HumanCampLayout.HouseholdOffset(a,10031,site,42)-HumanCampLayout.HouseholdOffset(b,10031,site,42)).Length<1e-12,"A shared household keeps the same street position when nearby admissions change.");
        double radius=HumanCampLayout.SettlementRadius(a,site,42);
        site.SettlementRadiusM=radius;
        check(Enumerable.Range(0,a.HouseholdSlotCount).All(i=>HumanCampLayout.HouseholdSlotOffset(a,i,site,42).Length<radius),"The computed city radius bounds every housing slot without depending on admitted members.");
        var lotPositions=Enumerable.Range(0,a.HouseholdSlotCount).Select(i=>HumanCampLayout.HouseholdSlotOffset(a,i,site,42)).ToArray();
        check(lotPositions.All(p=>p.Length>24),"The inner three-by-three lots remain available for a public square and hall.");
        check(Enumerable.Range(0,120).Select(site.StreetLayout.CourtForSlot).Distinct().All(i=>lotPositions.All(p=>(p-HumanCampLayout.HearthOffset(a,i,site,42)).Length>=7)),"City hearths occupy street frontage clear of household centres.");
        var nearPlan=HumanCampLayout.HouseholdPlan(site,new[]{a.Members.First(p=>p.HouseholdSlot==31)},42);var farPlan=HumanCampLayout.HouseholdSlotPlan(a,31,site,42);
        check(WorldJson.Write(nearPlan)==WorldJson.Write(farPlan),"Near household construction and distant slot projection use the same complete plan and footprint.");
        var grown=Page();grown.HouseholdSlotCount=5000;grown.People=25000;
        check(Enumerable.Range(0,120).All(i=>(HumanCampLayout.HouseholdSlotOffset(a,i,site,42)-HumanCampLayout.HouseholdSlotOffset(grown,i,site,42)).Length<1e-12),"Existing streets and households do not move as regional population expands.");
        foreach(var observer in new[]{new V(),HumanCampLayout.HouseholdSlotOffset(a,830,site,42),new V(10000,0,10000)})foreach(double range in new[]{0d,24,85,220})
        {
            var expected=Enumerable.Range(0,a.HouseholdSlotCount).Where(i=>(HumanCampLayout.HouseholdSlotOffset(a,i,site,42)-observer).Length<=range).OrderBy(i=>i).ToArray();
            var actual=HumanCampLayout.HouseholdSlotsNear(a,site,42,observer,range).OrderBy(i=>i).ToArray();
            check(actual.SequenceEqual(expected),"The bounded inverse street query matches actual nearby lots at radius "+range+"m.");
        }
        var group=new HumanGroupSituation{Band=a,Camp=site,Phase=HumanCampPhase.Occupied,LocalHour=12};
        var first=HumanCampLayout.Create(group,a,new V(1,0,0),6371000,42,supplyMaterials:false).ToDictionary(o=>o.Id);
        var second=HumanCampLayout.Create(group,b,new V(1,0,0),6371000,42,supplyMaterials:false).ToDictionary(o=>o.Id);
        var shared=first.Keys.Intersect(second.Keys).ToArray();
        check(shared.Length>4&&shared.All(id=>(first[id].Position-second[id].Position).Length<1e-12&&first[id].Heading==second[id].Heading),"Shared house, hearth and workplace identities retain their exact positions and headings across pages.");
        string commonHearth="hearth-"+HumanCampLayout.HouseholdCourt(a,10031,site);
        check(first.Keys.Any(id=>id.EndsWith(commonHearth))&&second.Keys.Any(id=>id.EndsWith(commonHearth)),"Communal hearth identity uses the permanent street frontage court rather than page order.");
        var smithBand=Page(1);smithBand.RoutineTechniques=Enumerable.Repeat(true,ForagerTechnology.Count).ToArray();
        var smithSite=new HumanCampSite{Id=91,Design=CampDesign.FreeformHouse,Cover=CampCover.Reed,Wall=CampWall.Daub,BuildingEra=2,IronSmithy=true,PermanentBase=true,SettlementRadiusM=radius,StreetLayout=site.StreetLayout};
        var smithObjects=HumanCampLayout.Create(new HumanGroupSituation{Band=smithBand,Camp=smithSite,Phase=HumanCampPhase.Occupied,LocalHour=11},smithBand,new V(1,0,0),637100,42);
        var forge=smithObjects.Single(c=>c.Id.EndsWith("-smithy-hearth"));var shop=smithObjects.Single(c=>c.Id.EndsWith("-smithy-canopy"));
        check(forge.NpcHousehold==10001&&forge.Copper.Gear.All(p=>p.OwnerHousehold==10001&&p.OwnerGroup==71)&&shop.NpcHousehold==10001,"The fixed real smith household owns its actual forge gear and finite covered workyard.");
        new CampState{Objects=smithObjects.ToList()}.Validate();
        var smith=smithBand.Members.Single();var smithStock=NpcBelongings.Seed(smith,smithBand,new V(1,0,0));
        check(NpcBelongings.Smith(smith,smithBand)&&NpcBelongings.ForTask(smithStock,"ForgeIron").Length==2&&NpcBelongings.ForTask(smithStock,"ForgeIron").All(p=>p.OwnerPerson==smith.Id),"One actual adult smith starts with the real individually owned hammer and tongs.");
        smithBand.RoutineTechniques[ForagerDevelopment.Bellows]=false;
        check(!NpcBelongings.SmithyBand(smithBand),"Knowing iron work alone does not generate a working smithy without actual bellows practice.");
        var forgeCopy=WorldJson.Read<CampObject>(WorldJson.Write(forge));forgeCopy.Copper.Validate();
        check(forgeCopy.Copper.CharcoalKg==2&&forgeCopy.Copper.Later.IronKg==.8,"The saved household forge retains its one finite initial charcoal and iron charge.");
        var charge=forgeCopy.Copper;LaterMetallurgy.BeginForge(charge,PossessionKind.IronNails);CopperWorking.Ignite(charge,true);int made=0;double ironOut=0;
        for(int step=0;step<1200;step++)
        {LaterMetallurgy.Advance(charge,10,20,.9,true,false,true,true);var product=LaterMetallurgy.TakeForge(charge,new V(1,0,0));if(product!=null){made++;ironOut+=product.LaterMetal.IronKg;}}
        charge.Validate();
        check(made>0&&made<5&&charge.CharcoalKg<.00001&&Math.Abs(charge.Later.IronKg+ironOut-.8)<1e-7&&Math.Abs(charge.CharcoalBurnedKg+charge.CharcoalKg-2)<1e-7,"Actual hot work makes finite iron nails, conserves both iron and charcoal and stops when its stock is exhausted.");
        var memory=new HumanLocalState{Camps=new List<HumanCampMemory>{new HumanCampMemory{Site=91,Group=71,Position=new V(1,0,0),ProjectedObjectIds=new List<string>{"removed-house-31"}}}};
        var decoded=WorldJson.Read<HumanLocalState>(WorldJson.Write(memory));decoded.Validate();
        var copy=decoded.Copy();copy.Camps[0].ProjectedObjectIds.Add("other");
        check(decoded.Camps[0].ProjectedObjectIds.SequenceEqual(new[]{"removed-house-31"})&&memory.Camps[0].ProjectedObjectIds.Count==1,"Current save/load and copies retain visited-page removal tombstones independently.");
    }

    // The input supplies real accepted world geometry and current regional
    // people/language data. Only a private copied regional fixture is enriched.
    public static void Run(string input,string output)
    {
        Directory.CreateDirectory(output);var checks=new List<string>();
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks.Add("PASS "+message);}
        Run(Check);var world=WorldFile.ReadFile(input);
        if(!Prehistory.Foraging(world.Prehistory))throw new Exception("Urban sampling checks require a current regional-history fixture.");
        var state=world.Prehistory.Copy();var f=state.Foragers;world.Prehistory=state;
        var source=f.Cohorts.Where(c=>c.Population>=1&&f.Districts[c.District].Cells.Length>0).OrderByDescending(c=>f.Districts[c.District].AreaKm2).First();
        var cohort=source;ForagerDemography.SetPopulation(cohort,100000);cohort.FoodSecurity=.95;cohort.Connectivity=.8;
        cohort.Knowledge=Enumerable.Repeat(1d,ForagerTechnology.Count).ToArray();cohort.Skill=Enumerable.Repeat(.25,ForagerTechnology.Count).ToArray();cohort.Use=Enumerable.Repeat(1d,ForagerTechnology.Count).ToArray();
        f.PopulationAt[cohort.District]=f.Seconds;f.Districts=(ForagerDistrict[])f.Districts.Clone();var d=f.Districts[cohort.District]=f.Districts[cohort.District].Copy();
        d.Productivity=900;d.CropSuitability=Enumerable.Repeat(.8,6).ToArray();d.HerdOpportunity=.8;
        f.Cultures[cohort.Culture].Residence=ForagerResidence.SettledVillage;
        f.Adoption[cohort.District]=new ForagerAdoptionPlan{Knowledge=Enumerable.Range(0,ForagerTechnology.Count).Select(_=>AdoptionCurve.Fixed(1)).ToArray(),Access=Enumerable.Range(0,ForagerTechnology.Count).Select(_=>AdoptionCurve.Fixed(1)).ToArray(),Use=Enumerable.Range(0,ForagerTechnology.Count).Select(_=>AdoptionCurve.Fixed(1)).ToArray()};
        var history=new Prehistory(world);string hash=state.ComputeHash();
        var a=history.ForagerBand(state,cohort.Id,0,Enumerable.Range(0,12));var b=history.ForagerBand(state,cohort.Id,0,Enumerable.Range(6,12));
        Check(a.People>600&&a.HouseholdSlotCount>48,"The fixture projects an actual city footprint while admitting only selected household slots.");
        Check(a.Members.Select(p=>p.HouseholdSlot).Distinct().Count()<=12&&b.Members.Select(p=>p.HouseholdSlot).Distinct().Count()<=12,"Explicit city pages materialize only their requested family slots.");
        var overlapA=a.Members.Where(p=>p.HouseholdSlot>=6&&p.HouseholdSlot<12).OrderBy(p=>p.Id).ToArray();
        var overlapB=b.Members.Where(p=>p.HouseholdSlot>=6&&p.HouseholdSlot<12).OrderBy(p=>p.Id).ToArray();
        Check(overlapA.Length>0&&WorldJson.Write(overlapA)==WorldJson.Write(overlapB),"Overlapping city pages preserve exact person identities, names, family links, appearance and skills.");
        var clock=new HumanLifeClock(f.Seconds,0,60,1,1);var life=new HumanLocalLife(world,history,(people,site,anchor)=>CityStreetLayout.Prepare(world.Recipe.Seed,site.Id,(x,z)=>new CityStreetGround(100)));var group=life.Group(state,clock,cohort.Id,0);
        Check(group.Camp.StreetLayout==null,"Demographic city inspection does not prepare or publish a provisional street layout.");life.PrepareCityLayout(group,group.Camp.Position);
        var streets=group.Camp.StreetLayout;var commonSlots=streets.CourtSlots(streets.CourtForSlot(6));
        var pageA=history.ForagerBand(state,cohort.Id,0,commonSlots.Concat(streets.CourtSlots(streets.CourtForSlot(0))));
        var pageB=history.ForagerBand(state,cohort.Id,0,commonSlots.Concat(streets.CourtSlots(streets.CourtForSlot(100))));
        var commonPeople=pageA.Members.Where(p=>commonSlots.Contains(p.HouseholdSlot)).ToArray();
        foreach(double hour in new[]{2d,8,13,20})
        {
            group.LocalHour=hour;
            Check(commonPeople.Length>0&&commonPeople.Take(8).All(person=>WorldJson.Write(life.Activity(group,pageA,person,clock))==WorldJson.Write(life.Activity(group,pageB,pageB.Members.First(p=>p.Id==person.Id),clock))),"Local court routines, companions and destinations remain identical across overlapping pages at hour "+hour+".");
        }
        var defaultPage=history.ForagerBand(state,cohort.Id);
        Check(defaultPage.Members.Select(p=>p.HouseholdSlot).Distinct().Count()<=48,"The ordinary city sampling API cannot materialize every city household by accident.");
        var admitted=history.ForagerBandFootprintsNear(state,a.Home,2,_=>false);
        Check(admitted.Any(p=>p.Id==a.Id&&p.People>600),"A major city remains locally present when rural scale-thinning rejects every small community.");
        Check(state.ComputeHash()==hash,"Local city, household and person projection does not alter authoritative regional history.");
        File.WriteAllLines(Path.Combine(output,"urban-projection-checks.txt"),checks);
        File.WriteAllText(Path.Combine(output,"urban-projection.json"),JsonSerializer.Serialize(new{checks=checks.Count,cityPopulation=a.People,householdSlots=a.HouseholdSlotCount,pagePeople=a.Members.Length,overlapPeople=overlapA.Length},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine("Urban projection PASS: "+checks.Count+" checks.");
    }
}
