using System;
using System.Collections.Generic;
using System.Linq;

namespace WorldGen.Core
{
    // The same material-backed structures as player construction. Only nearby
    // camps are materialised; this creates no permanent world-sized object list.
    public static class HumanCampLayout
    {
        public static bool DurableHome(CampDesign design)=>design==CampDesign.TimberRoundhouse||design==CampDesign.TimberOvalHouse||design==CampDesign.SunkenHouse||design==CampDesign.FreeformHouse;
        static bool Village(HumanCampSite site)=>site.PermanentBase||DurableHome(site.Design);
        static int SlotCount(ForagerBandSample people)=>people.HouseholdSlotCount>0?people.HouseholdSlotCount:Math.Max(2,(int)Math.Ceiling(people.People/5d));
        static double CityOrientation(HumanCampSite site,int seed)=>Rng.Value(seed,"city-streets",unchecked((int)site.Id^(int)(site.Id>>32)))*Math.PI*2;
        public static double HouseholdHeading(HumanCampSite site,int seed)=>CityOrientation(site,seed)*180/Math.PI;
        static (int x,int z) SpiralCell(int slot)
        {
            if(slot<=0)return(0,0);int ring=(int)Math.Ceiling((Math.Sqrt(slot+1d)-1)*.5),side=ring*2;
            long distance=(long)(side+1)*(side+1)-1-slot;
            if(distance<side)return(ring-(int)distance,-ring);distance-=side;
            if(distance<side)return(-ring,-ring+(int)distance);distance-=side;
            if(distance<side)return(-ring+(int)distance,ring);distance-=side;
            return(ring,ring-(int)distance);
        }
        static long SpiralSlot(int x,int z)
        {
            int ring=Math.Max(Math.Abs(x),Math.Abs(z));if(ring==0)return 0;
            long last=(long)(ring*2+1)*(ring*2+1)-1;
            return z==-ring?last-(ring-x):x==-ring?last-(ring*2L+z+ring):z==ring?last-(ring*4L+x+ring):last-(ring*6L+ring-z);
        }
        public static V HouseholdSlotOffset(ForagerBandSample people,int slot,HumanCampSite site,int seed)
        {
            var cell=SpiralCell(Math.Max(0,slot)+9);return StreetPoint(cell.x,cell.z,site,seed);
        }
        static V StreetPoint(int cellX,int cellZ,HumanCampSite site,int seed)
        {
            double x=cellX*18+4*Math.Floor((cellX+2)/4d),z=cellZ*18+4*Math.Floor((cellZ+2)/4d);
            double phase=CityOrientation(site,seed),east=x+1.4*Math.Sin(z*.045+phase)+.65*Math.Sin(x*.09+phase),north=z+1.4*Math.Sin(x*.04+phase*2)+.65*Math.Sin(z*.08+phase);
            return new V(east*Math.Cos(phase)+north*Math.Sin(phase),0,north*Math.Cos(phase)-east*Math.Sin(phase));
        }
        // Invert the street rotation and visit only nearby integer lots. The
        // spiral inverse gives stable source slots without walking the city.
        public static IEnumerable<int> HouseholdSlotsNear(ForagerBandSample people,HumanCampSite site,int seed,V observerOffset,double radiusM)
        {
            if(radiusM<0)yield break;double a=CityOrientation(site,seed),x=observerOffset.X*Math.Cos(a)-observerOffset.Z*Math.Sin(a),z=observerOffset.Z*Math.Cos(a)+observerOffset.X*Math.Sin(a);
            int minX=(int)Math.Floor((x-radiusM-8)/19),maxX=(int)Math.Ceiling((x+radiusM+8)/19),minZ=(int)Math.Floor((z-radiusM-8)/19),maxZ=(int)Math.Ceiling((z+radiusM+8)/19),count=SlotCount(people);
            int ring=(int)Math.Ceiling((Math.Sqrt(count+9d)-1)*.5);minX=Math.Max(minX,-ring);maxX=Math.Min(maxX,ring);minZ=Math.Max(minZ,-ring);maxZ=Math.Min(maxZ,ring);
            for(int ix=minX;ix<=maxX;ix++)for(int iz=minZ;iz<=maxZ;iz++)
            {
                long slot=SpiralSlot(ix,iz)-9;if(slot<0||slot>=count)continue;
                var at=HouseholdSlotOffset(people,(int)slot,site,seed);double dx=at.X-observerOffset.X,dz=at.Z-observerOffset.Z;
                if(dx*dx+dz*dz<=radiusM*radiusM)yield return(int)slot;
            }
        }
        public static double SettlementRadius(ForagerBandSample people,HumanCampSite site,int seed)
        {
            int ring=(int)Math.Ceiling((Math.Sqrt(SlotCount(people)+9d)-1)*.5);
            return (19*ring+5)*Math.Sqrt(2)+18;
        }
        public static int HouseholdSlot(ForagerBandSample people,long household)
        {
            int slot=people.Members.FirstOrDefault(p=>p.Household==household)?.HouseholdSlot??-1;
            return slot>=0?slot:(int)(Rng.Mix((uint)household^(uint)(household>>32))%(uint)SlotCount(people));
        }
        public static CampBlueprint HouseholdPlan(HumanCampSite site,ForagerPersonSample[] household,int seed)
        {
            if(site.SettlementRadiusM>0)return HouseholdSlotPlan(null,Math.Max(0,household.FirstOrDefault()?.HouseholdSlot??0),site,seed);
            long id=household.Length>0?household[0].Household:0;int layoutSeed=unchecked(seed^(int)id^(int)(id>>32)^(int)site.Id);
            var plan=CampBlueprints.Create(site.Design,site.ShelterWidth+.18*Math.Max(0,household.Length-4),site.ShelterDepth+.15*Math.Max(0,household.Length-4),site.Cover,layoutSeed:layoutSeed);
            int places=(int)Math.Ceiling(household.Sum(p=>p.AgeYears>=13?1:p.AgeYears<3?.2:.55));
            if(CampBlueprints.Has(plan.Design,CampFunction.Shelter))
            {
                for(int step=0;step<36&&CampBlueprints.SleepingPlaces(plan)<places;step++)
                {
                    var limits=CampBlueprints.Limits(plan.Design);double w=plan.WidthM,d=plan.DepthM;
                    if(w<limits.maxW&&(w<=d||d>=limits.maxD))w+=.25;else if(d<limits.maxD)d+=.25;else break;
                    plan=CampBlueprints.Create(plan.Design,w,d,plan.Cover,layoutSeed:layoutSeed);
                }
                if(CampBlueprints.SleepingPlaces(plan)<places&&plan.Design!=CampDesign.ConicalTent)
                    plan=CampBlueprints.Create(DurableHome(plan.Design)?CampDesign.TimberOvalHouse:CampDesign.LongHut,Math.Max(3,plan.WidthM),Math.Min(DurableHome(plan.Design)?9:8,places*1.7/.75/Math.Max(3,plan.WidthM)),plan.Cover,layoutSeed:layoutSeed);
            }
            plan.StoneFootings=site.StoneFootings&&DurableHome(plan.Design);
            if(DurableHome(plan.Design)){plan.Wall=site.Wall;plan.FlatRoof=site.FlatRoof;plan.RoofEntry=site.RoofEntry;if(plan.FlatRoof)plan.Footprint=BuildingFootprint.Rectangle(plan.WidthM,plan.DepthM);}
            plan.BuildingEra=site.BuildingEra;if(plan.BuildingEra>0)LaterDwellings.FitPlan(plan,household.Length);
            return plan;
        }
        public static CampBlueprint HouseholdSlotPlan(ForagerBandSample people,int slot,HumanCampSite site,int seed)
        {
            int layoutSeed=unchecked(seed^(int)site.Id^(int)(site.Id>>32)^slot*7919);
            double jitter=Rng.Value(layoutSeed,"city-house-width",0),depth=Rng.Value(layoutSeed,"city-house-depth",0);
            var plan=CampBlueprints.Create(site.Design,site.ShelterWidth+jitter*.6,site.ShelterDepth+depth*.8,site.Cover,layoutSeed:layoutSeed);
            plan.StoneFootings=site.StoneFootings;plan.Wall=site.Wall;plan.FlatRoof=site.FlatRoof;plan.RoofEntry=site.RoofEntry;plan.BuildingEra=site.BuildingEra;
            if(plan.BuildingEra>0)LaterDwellings.FitPlan(plan,5);
            else if(plan.FlatRoof)plan.Footprint=BuildingFootprint.Rectangle(plan.WidthM,plan.DepthM);
            return plan;
        }
        static double HouseRadius(ForagerBandSample people,HumanCampSite site,int seed)
        {
            if(people.People>600||site.BuildingEra>0)return 8.5;
            if(site.HouseholdRadiusM<=0)
                site.HouseholdRadiusM=people.Members.GroupBy(p=>p.Household).Select(h=>HouseholdPlan(site,h.ToArray(),seed)).Select(p=>Math.Sqrt(p.WidthM*p.WidthM+p.DepthM*p.DepthM)*.5).DefaultIfEmpty(3).Max();
            return site.HouseholdRadiusM;
        }
        static V ClusterCenter(int cluster,double radius,long site,int seed)
        {
            if(cluster==0)return new V();
            double angle=cluster*2.399963229728653+Rng.Value(seed,"village-courts",unchecked((int)site^(int)(site>>32)))*Math.PI*2;
            double distance=(4*radius+18)*Math.Sqrt(cluster);
            return new V(Math.Sin(angle)*distance,0,Math.Cos(angle)*distance);
        }
        public static V HouseholdOffset(ForagerBandSample people,long household,HumanCampSite site,int seed)
        {
            if(people.People>600)return HouseholdSlotOffset(people,HouseholdSlot(people,household),site,seed);
            if(!Village(site))return HouseholdOffset(people,household,site.Id,seed);
            var homes=people.Members.Select(p=>p.Household).Distinct().OrderBy(h=>h).ToArray();int index=Math.Max(0,Array.IndexOf(homes,household));
            double radius=HouseRadius(people,site,seed),orientation=Rng.Value(seed,"village-house",unchecked((int)site.Id^(int)(site.Id>>32)))*Math.PI*2;
            if(site.FlatRoof)
            {
                // Two adjoining rectilinear households form a small block;
                // three metre pedestrian lanes separate blocks and rows.
                var plans=people.Members.GroupBy(p=>p.Household).Select(h=>HouseholdPlan(site,h.ToArray(),seed)).ToArray();double w=plans.Max(p=>p.WidthM),d=plans.Max(p=>p.DepthM);
                int block=index/2;return new V((block%3)*((w+.12)*2+3)+(index%2)*(w+.12),0,(block/3)*(d+3));
            }
            double angle=orientation+index%3*Math.PI*2/3;
            return ClusterCenter(index/3,radius,site.Id,seed)+new V(Math.Sin(angle)*(radius+4.5),0,Math.Cos(angle)*(radius+4.5));
        }
        public static double Radius(ForagerBandSample people,HumanCampSite site,int seed)
            =>people.People>600?SettlementRadius(people,site,seed):people.Members.Select(p=>p.Household).Distinct().Select(h=>HouseholdOffset(people,h,site,seed).Length+HouseRadius(people,site,seed)).DefaultIfEmpty(6).Max()+4;
        public static V HearthOffset(ForagerBandSample people,int hearth,HumanCampSite site,int seed)
        {
            if(people.People>600)
            {
                var cell=SpiralCell(hearth*3+9);
                return(StreetPoint(cell.x,cell.z,site,seed)+StreetPoint(cell.x+1,cell.z,site,seed)+StreetPoint(cell.x,cell.z+1,site,seed)+StreetPoint(cell.x+1,cell.z+1,site,seed))/4;
            }
            if(site.FlatRoof){var homes=people.Members.Select(p=>p.Household).Distinct().OrderBy(h=>h).ToArray();if(homes.Length==0)return new V();var at=HouseholdOffset(people,homes[Math.Min(homes.Length-1,hearth*3)],site,seed);double depth=people.Members.GroupBy(p=>p.Household).Select(h=>HouseholdPlan(site,h.ToArray(),seed).DepthM).Max();return at+new V(0,0,depth*.5+1.5);}
            return Village(site)?ClusterCenter(hearth,HouseRadius(people,site,seed),site.Id,seed):HearthOffset(people,hearth,site.Id,seed);
        }
        public static void FitShelter(CampObject shelter,double[] floorHeights,double completion=1)
        {
            if(shelter?.Blueprint==null||floorHeights==null||floorHeights.Length!=9||floorHeights.Any(h=>!double.IsFinite(h)))throw new ArgumentException("A shelter and nine finite footing heights are required.");
            shelter.Blueprint.FloorHeights=(double[])floorHeights.Clone();FillShelter(shelter,D.Clamp(completion));
        }
        static void FillShelter(CampObject shelter,double completion)
        {
            var plan=shelter.Blueprint;var components=CampBlueprints.Components(plan).OrderBy(c=>c.Stage).ToArray();plan.Parts.Clear();
            double budget=components.Sum(c=>c.Seconds)*completion;
            foreach(var part in components)
            {
                if(budget+1e-7<part.Seconds)break;budget-=part.Seconds;
                if(part.Kind==CampPartKind.Earthwork){plan.Parts.Add(new CampPartState{Key=part.Key,WorkSeconds=part.Seconds,Materials=new List<Possession>()});continue;}
                var kind=part.Kind==CampPartKind.Stonework?PossessionKind.LargeRock:part.Kind==CampPartKind.Bonework?PossessionKind.Bone:part.Kind==CampPartKind.Binding?PossessionKind.Cordage:part.Kind==CampPartKind.Floor?PossessionKind.WovenMat:part.Kind==CampPartKind.Reedwork?PossessionKind.ReedBundle:part.Kind==CampPartKind.Wall?plan.Cover==CampCover.Hide?PossessionKind.WorkedHide:plan.Cover==CampCover.Bark?PossessionKind.BarkSheet:PossessionKind.ReedBundle:part.Kind==CampPartKind.Cover?plan.Cover==CampCover.Hide?PossessionKind.WorkedHide:plan.Cover==CampCover.Bark?PossessionKind.BarkSheet:plan.Cover==CampCover.Reed?PossessionKind.ReedBundle:PossessionKind.DryGrass:PossessionKind.Branch;
                var material=PortableTechnology.Item(kind)!=null?PortableTechnology.Create(kind,shelter.Position):new Possession{Kind=kind,Position=shelter.Position,WoodSoundness=.9,WoodStraightness=.8};
                if(part.Kind==CampPartKind.Wall&&plan.Wall!=CampWall.Wattle||part.Kind==CampPartKind.RoofEarth){kind=part.Kind==CampPartKind.RoofEarth?PossessionKind.Daub:NeolithicConstruction.WallItem(plan.Wall);material=PortableTechnology.Item(kind)!=null?PortableTechnology.Create(kind,shelter.Position):new Possession{Kind=kind,Position=shelter.Position};if(kind==PossessionKind.DriedMudBrick){material.Dried=true;material.DryingSeconds=NeolithicConstruction.DrySeconds;}}
                if(part.Key.StartsWith("later-footing-",StringComparison.Ordinal)){kind=PossessionKind.LargeRock;material=new Possession{Kind=kind,Position=shelter.Position,Variant=ToolStone.Encode(ToolStoneMaterial.Granite,0),WidthM=.2,DepthM=.2,HeightM=.2,MassKg=20};}
                material.Id=shelter.Id+"-material-"+part.Key;
                material.OwnerGroup=shelter.NpcGroup;material.OwnerHousehold=shelter.NpcHousehold;
                if(part.Kg>0)material.MassKg=part.Kg;
                if(part.Kind==CampPartKind.Deck){material.HeightM=1;material.WidthM=.03;material.WoodSoundness=.9;}
                if(part.Kg==0){material.HeightM=part.LengthM+.01;material.WidthM=part.WidthM*1.1;material.DepthM=material.WidthM;material.MassKg=Math.Max(.01,material.HeightM*material.WidthM*material.WidthM*450);}
                plan.Parts.Add(new CampPartState{Key=part.Key,WorkSeconds=part.Seconds,Materials=new List<Possession>{material}});
            }
        }
        public static void AgeBedding(CampObject bed,double calendarDays,double annualRainMm)
        {
            if(bed.Kind!=CampKind.Bedding||calendarDays<=0)return;
            double decay=annualRainMm>2000?28:annualRainMm>800?60:120;
            foreach(var material in bed.Materials)if(!CampRules.Hide(material))material.MassKg*=Math.Exp(-calendarDays/decay);
            bed.Materials.RemoveAll(material=>material.MassKg<.000001);
        }
        public static V HouseholdOffset(ForagerBandSample people,long household,long site,int seed)
        {
            var homes=people.Members.Select(p=>p.Household).Distinct().OrderBy(h=>h).ToArray();int index=Array.IndexOf(homes,household);
            double orientation=Rng.Value(seed,"camp-layout",unchecked((int)site^(int)(site>>32)))*Math.PI*2;
            double jitter=Rng.Value(seed,"household-layout",unchecked((int)household^(int)(household>>32)));
            if(people.Residence==ForagerResidence.AquaticResidence)
            {
                double across=(index/2-(Math.Ceiling(homes.Length/2d)-1)*.5)*6.2;
                double along=(index%2==0?-1:1)*(4.3+jitter*.6);
                return new V(across*Math.Cos(orientation)+along*Math.Sin(orientation),0,along*Math.Cos(orientation)-across*Math.Sin(orientation));
            }
            if(people.Residence==ForagerResidence.CollectorCamps)
            {
                int cluster=index/3,clusters=(int)Math.Ceiling(homes.Length/3d);double theta=(index%3)*Math.PI*2/3+orientation;
                double cx=(cluster%3-(Math.Min(3,clusters)-1)*.5)*15,cz=(cluster/3-(Math.Ceiling(clusters/3d)-1)*.5)*15;
                double east=cx+Math.Sin(theta)*4.2,north=cz+Math.Cos(theta)*4.2;
                return new V(east*Math.Cos(orientation)+north*Math.Sin(orientation),0,north*Math.Cos(orientation)-east*Math.Sin(orientation));
            }
            double bearing=orientation+Math.PI*2*Math.Max(0,index)/Math.Max(1,homes.Length)+(jitter-.5)*.35;
            double ring=Math.Max(6,Math.Sqrt(homes.Length)*3.6)*(.85+.3*Rng.Value(seed,"household-court",unchecked((int)household)));
            return new V(Math.Sin(bearing)*ring,0,Math.Cos(bearing)*ring);
        }
        public static double Radius(ForagerBandSample people,long site,int seed)
            =>people.Members.Select(p=>p.Household).Distinct().Select(h=>HouseholdOffset(people,h,site,seed).Length).DefaultIfEmpty(6).Max()+6;
        public static V HearthOffset(ForagerBandSample people,int hearth,long site,int seed)
        {
            var homes=people.Members.Select(p=>p.Household).Distinct().OrderBy(h=>h).Skip(hearth*3).Take(3).ToArray();
            if(homes.Length==0)return new V();var sum=new V();foreach(long h in homes)sum+=HouseholdOffset(people,h,site,seed);
            return sum/homes.Length*(people.Residence==ForagerResidence.CollectorCamps?.96:people.Residence==ForagerResidence.AquaticResidence?.85:.42);
        }
        public static CampObject[] Create(HumanGroupSituation group,ForagerBandSample people,V anchor,double radiusM,int seed,double campSeconds=0,bool supplyMaterials=true)
        {
            if(group.Phase==HumanCampPhase.Travelling)return Array.Empty<CampObject>();
            var result=new List<CampObject>();long band=group.Band.Id,site=group.Camp.Id;
            string prefix="npc-"+band.ToString("x")+"-"+site.ToString("x");
            double Unit(string stream,long key)=>Rng.Value(seed,stream,unchecked((int)key^(int)(key>>32)));
            V At(double east,double north)
            {
                var e=V.Cross(new V(0,0,1),anchor).Unit;if(e.Length<.1)e=new V(0,1,0);var n=V.Cross(anchor,e).Unit;
                double length=Math.Sqrt(east*east+north*north);return length<1e-6?anchor:(anchor*Math.Cos(length/radiusM)+(e*east+n*north)*(Math.Sin(length/radiusM)/length)).Unit;
            }
            CampObject Object(CampKind kind,string name,V position)=>new CampObject{Id=prefix+"-"+name,Kind=kind,NpcGroup=band,NpcSite=site,Position=position,WeatheredThroughCalendarDay=Math.Max(0,group.ArrivalDay),LastSimulatedSeconds=campSeconds,Heading=Unit("camp-orientation",site)*360};
            Possession Item(PossessionKind kind,V position,string key,double kg=0)
            {
                var p=PortableTechnology.Item(kind)!=null?PortableTechnology.Create(kind,position):new Possession{Kind=kind,Position=position,WoodSoundness=.9,WoodStraightness=.8};
                p.Id=prefix+"-material-"+key;p.OwnerGroup=band;p.OwnerName=people.Name;if(kg>0)p.MassKg=kg;return p;
            }
            double completion=group.Phase==HumanCampPhase.SettingUp?group.Progress:group.Phase==HumanCampPhase.Travelling?0:1;
            var households=people.Members.GroupBy(p=>p.Household).OrderBy(h=>h.Key).ToArray();
            bool city=people.People>600;
            var courts=city?households.Select(h=>HouseholdSlot(people,h.Key)/3).Distinct().OrderBy(k=>k).ToArray():Enumerable.Range(0,Math.Max(1,(int)Math.Ceiling(households.Length/3d))).ToArray();
            double ring=Math.Max(6,Math.Sqrt(households.Length)*3.6),orientation=Unit("camp-layout",site)*Math.PI*2;
            foreach(var household in households)
            {
                var offset=HouseholdOffset(people,household.Key,group.Camp,seed);var court=HearthOffset(people,city?HouseholdSlot(people,household.Key)/3:Array.IndexOf(households,household)/3,group.Camp,seed);double bearing=Math.Atan2(offset.X-court.X,offset.Z-court.Z);
                var position=At(offset.X,offset.Z);
                double floorW=group.Camp.ShelterWidth,floorD=group.Camp.ShelterDepth;
                if(group.Camp.ShelterAvailable)
                {
                    var shelter=Object(CampKind.Blueprint,city?"house-slot-"+HouseholdSlot(people,household.Key):"house-"+household.Key,position);
                    shelter.NpcHousehold=household.Key;
                    shelter.Heading=bearing*180/Math.PI+180; // openings face the shared centre
                    if(group.Camp.FlatRoof)shelter.Heading=0;
                    if(city)shelter.Heading=HouseholdHeading(group.Camp,seed);
                    var plan=HouseholdPlan(group.Camp,household.ToArray(),seed);shelter.Blueprint=plan;
                    if(plan.Design==CampDesign.LeanTo)shelter.Heading=bearing*180/Math.PI; // high/open side is local -Z
                    floorW=plan.WidthM;floorD=plan.DepthM;
                    if(Village(group.Camp)){shelter.ClearedWidthM=floorW+.8;shelter.ClearedDepthM=floorD+.8;}
                    if(supplyMaterials)
                    {
                        FillShelter(shelter,group.Phase==HumanCampPhase.Packing?1:completion);
                        if(group.Phase==HumanCampPhase.Packing)
                        {
                            var portable=CampBlueprints.Components(plan).Where(p=>NpcCampWork.Portable(plan,p,group.Camp.CarryPoles||plan.Design==CampDesign.ConicalTent)).OrderByDescending(p=>p.Stage).ToArray();
                            foreach(var p in portable.Take((int)(portable.Length*group.Progress)))plan.Parts.RemoveAll(s=>s.Key==p.Key);
                        }
                    }
                    result.Add(shelter);
                }
                {
                    var bed=Object(CampKind.Bedding,city?"bed-slot-"+HouseholdSlot(people,household.Key):"bed-"+household.Key,position);bed.Heading=bearing*180/Math.PI;
                    if(city)bed.Heading=HouseholdHeading(group.Camp,seed);
                    bed.NpcHousehold=household.Key;
                    bed.ClearedWidthM=floorW;bed.ClearedDepthM=floorD;
                    if(supplyMaterials)bed.Materials.Add(Item(group.Camp.Cover==CampCover.Reed?PossessionKind.ReedBundle:PossessionKind.DryGrass,position,"bed-"+household.Key,.9+Math.Min(5,household.Count())*.5));result.Add(bed);
                }
            }
            if(group.Band.Techniques[5])
            {
                foreach(int k in courts)
                {
                    var hearthOffset=HearthOffset(people,k,group.Camp,seed);var position=At(hearthOffset.X,hearthOffset.Z);
                    var fire=Object(CampKind.Fire,"hearth-"+k,position);fire.AshKg=.12;
                    // Shared meals and evening seats need a usable trampled
                    // court, not only a bare patch underneath the flame itself.
                    fire.ClearedWidthM=fire.ClearedDepthM=7;
                    fire.Materials.Add(Item(PossessionKind.KindlingBundle,position,"hearth-"+k+"-kindling",.18));
                    var wood=Item(PossessionKind.Branch,position,"hearth-"+k+"-wood",2.4);wood.HeightM=.4;wood.WidthM=.04;wood.DepthM=.04;fire.Materials.Add(wood);
                    bool active=group.LocalHour<8||group.LocalHour>16||group.Camp.Cover==CampCover.Hide;
                    fire.Burning=supplyMaterials&&active&&group.Phase!=HumanCampPhase.Packing;fire.EmberSeconds=supplyMaterials?(active?3600:1600):0;if(!supplyMaterials){fire.Materials.Clear();fire.AshKg=0;}result.Add(fire);
                }
            }
            if(Village(group.Camp))
            {
                double houseRadius=HouseRadius(people,group.Camp,seed);
                double workOrientation=Rng.Value(seed,"village-house",unchecked((int)site^(int)(site>>32)))*Math.PI*2;
                foreach(int k in courts)
                {
                    var centre=HearthOffset(people,k,group.Camp,seed);
                    void Workplace(CampDesign design,string name,double angle,double w,double d)
                    {
                        var offset=centre+new V(Math.Sin(angle)*(houseRadius+5.5),0,Math.Cos(angle)*(houseRadius+5.5));
                        if(city){double side=name=="shared-cache"?-2.4:2.4,a=CityOrientation(group.Camp,seed);offset=centre+new V(Math.Cos(a)*side,0,-Math.Sin(a)*side);}
                        var work=Object(CampKind.Blueprint,name+"-"+k,At(offset.X,offset.Z));
                        work.Heading=angle*180/Math.PI+180;work.Blueprint=CampBlueprints.Create(design,w,d,group.Camp.Cover,layoutSeed:unchecked(seed+(int)site+k*7919));
                        if(city)work.Heading=HouseholdHeading(group.Camp,seed);
                        work.ClearedWidthM=work.Blueprint.WidthM+1;work.ClearedDepthM=work.Blueprint.DepthM+1;
                        if(supplyMaterials)FillShelter(work,completion);result.Add(work);
                    }
                    if(people.Techniques.Length>32&&people.Techniques[32])Workplace(CampDesign.RaisedCache,"shared-cache",workOrientation+Math.PI/3,2.2,1.4);
                    if(people.Techniques.Length>23&&people.Techniques[23])Workplace(CampDesign.DryingRack,"drying-work",workOrientation+Math.PI,2.2,.7);
                }
            }
            if(city&&group.Camp.BuildingEra>0&&households.Any(h=>HouseholdOffset(people,h.Key,group.Camp,seed).Length<180))
            {
                // The reserved centre is a shared assembly/work place. Its
                // existence does not assign every culture a king or temple.
                var hall=Object(CampKind.Blueprint,"public-hall",anchor);hall.Heading=HouseholdHeading(group.Camp,seed);
                var plan=CampBlueprints.Create(CampDesign.FreeformHouse,8,12,CampCover.Reed,layoutSeed:unchecked(seed^(int)site));
                plan.BuildingEra=group.Camp.BuildingEra;plan.Wall=group.Camp.Wall;plan.FlatRoof=group.Camp.FlatRoof;plan.StoneFootings=true;
                plan.Footprint=BuildingFootprint.Rectangle(8,12);hall.Blueprint=plan;hall.ClearedWidthM=9;hall.ClearedDepthM=13;
                if(supplyMaterials)FillShelter(hall,completion);result.Add(hall);
                if(people.Techniques.Length>ForagerDevelopment.MarketExchange&&people.Techniques[ForagerDevelopment.MarketExchange])
                    for(int side=-1;side<=1;side+=2)
                    {
                        double a=CityOrientation(group.Camp,seed),x=side*16*Math.Cos(a),z=-side*16*Math.Sin(a);
                        var stall=Object(CampKind.Blueprint,"market-canopy-"+side,At(x,z));stall.Heading=hall.Heading;
                        stall.Blueprint=CampBlueprints.Create(CampDesign.OpenCanopy,4,3,CampCover.Reed,layoutSeed:unchecked(seed+(int)site+side));stall.ClearedWidthM=5;stall.ClearedDepthM=4;
                        if(supplyMaterials)FillShelter(stall,completion);result.Add(stall);
                    }
            }
            foreach(var obj in result)foreach(var material in obj.OwnedMaterials()){material.OwnerGroup=band;material.OwnerHousehold=obj.NpcHousehold;material.OwnerName=people.Name;}
            return result.ToArray();
        }
    }
}
