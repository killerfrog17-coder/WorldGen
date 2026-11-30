using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using WorldGen.Core;
using WorldGen.Presentation;

public sealed partial class LocalTerrainExplorer
{
    sealed class LivingGroup
    {
        public HumanGroupSituation Situation;public ForagerBandSample Residents;public HumanActivitySample[] Activities;
        public V Anchor;public bool Grounded,CampLoaded,TraceOnly;public int PlacementAttempt,ConstructionStep=-1;public double LastSeen,TraceAge;
        public bool CampPageDirty;public double CampPageRetryAt;public readonly HashSet<string> UrbanObjectIds=new HashSet<string>();
        public CampObject[] UrbanProjection;public bool UrbanPageReady;
        public string GroundRejectReason="awaiting survey";public int GroundRejectedWater,GroundRejectedSlope,GroundRejectedSolid,GroundMissingTerrain;
        public V? CityRecommendedAnchor;public CityStreetLayout CityRecommendedLayout;public string CityAdmissionFailure="";public bool CityAdmissionBlocked;
        public bool BandHas(int k)=>(Residents?.Techniques??Situation.Band.Techniques)[k];
        public HumanActivitySample TenderDuty;public CampObject TendedFire;public double TendUntil,NextTend;
        public NpcResourceSites Resources;
        public ForagerSocialLife Social;public ForagerCulture SocialCulture;
        public ForagerCulture PolicyBasis,PolicyCulture;public double PolicySharing=-2,PolicyVisitors=-2;
        public NpcSiteSurvey SiteSurvey;public double SiteSurveyRadius=200,PlannedSolarDay;public bool NeedsCampWork;
        public readonly HashSet<long> CampWorkers=new HashSet<long>();public double CampWorkersAt;
        public long MaterialStockSite;public double MaterialStockRadius;
        public CampObject FishWeir;public long WeirSite;public bool MayPlanWeir,InheritedWeir;public int WeirProbe;public double WeirSurveyAt;
        public V? FarmCandidate;public V FarmField;public int FarmProbe;public Possession FarmSeed;public BuildingFootprint FarmOutline;
    }
    sealed class LivingPacket
    {
        public HumanGroupSituation[] Groups;public double SolarDay;public PrehistoryState Source;
        public readonly Dictionary<long,ForagerBandSample> Residents=new Dictionary<long,ForagerBandSample>();
        public readonly Dictionary<long,CampObject[]> UrbanProjections=new Dictionary<long,CampObject[]>();
        public readonly HashSet<ulong> UrbanClearings=new HashSet<ulong>();
        public ulong[] UrbanClearingIds=Array.Empty<ulong>();
        public readonly Dictionary<long,(V Anchor,string Reason)> RejectedCityAnchors=new Dictionary<long,(V,string)>();
        public readonly Dictionary<long,(V Anchor,CityStreetLayout Layout)> CityRecommendations=new Dictionary<long,(V,CityStreetLayout)>();
        public readonly Dictionary<long,string> CityCapacityFailures=new Dictionary<long,string>();
        public readonly Dictionary<long,HumanActivitySample[]> Activities=new Dictionary<long,HumanActivitySample[]>();public readonly List<HumanCampTrace> Traces=new List<HumanCampTrace>();public double Milliseconds;
    }
    HumanLocalLife livingPlanner;Task<LivingPacket> livingWork;LivingPacket livingPending;double livingQueryAt,livingLastMs,livingTerrainAt;
    double livingCampLifeAt,livingTickMs;
    bool livingBenchmarkFreeze;
    readonly bool profileLiving=Environment.GetCommandLineArgs().Contains("--worldgen-npc-perf");
    readonly double[] livingCosts=new double[5];
    long LivingCost(int slot,long start)
    {if(!profileLiving)return 0;livingCosts[slot]+=ElapsedHumanMs(start);return System.Diagnostics.Stopwatch.GetTimestamp();}
    readonly Dictionary<long,LivingGroup> livingGroups=new Dictionary<long,LivingGroup>();
    readonly Dictionary<long,LivingGroup> livingTraces=new Dictionary<long,LivingGroup>();
    readonly Dictionary<long,HumanActor> livingPeople=new Dictionary<long,HumanActor>();
    LivingGroup[] livingOrdered=Array.Empty<LivingGroup>();readonly List<HumanActor> retiredLivingPeople=new List<HumanActor>();
    HumanLocalState LivingState=>PlayerRules.Humans??(PlayerRules.Humans=new HumanLocalState());
    public event Action<HumanPersonMemory> OfficeholderDeathReported;
    HumanLifeClock LivingClock=>new HumanLifeClock(PlayCalendar.Seconds(PlayerRules,SimulationTime.Seconds(sourceWorld.Prehistory)),PlayerRules.SolarDays,
        PlayerRules.Settings.RealMinutesPerDay,PlayerRules.Settings.CalendarDaysPerDay,HorizontalScale,PlayerRules.PrimeMeridianLongitude);
    public string LivingHumanDebug=>livingGroups.Count+" communities / 50 km · "+livingPeople.Count+" residents · "+livingLastMs.ToString("F1")+" ms background query";
    static uint HumanHash(long id)=>Rng.Mix((uint)id^(uint)(id>>32));
    string HumanTargetLabel(HumanActor actor)
    {
        string condition=actor.Health<=0?"corpse":actor.Health.ToString("0.#")+"/100 HP";
        if(actor.Resident==null)return "Human · "+condition;
        var f=sourceWorld.Prehistory.Foragers;var group=livingGroups.TryGetValue(actor.GroupId,out var value)?value:null;
        return actor.Resident.Name+" · "+actor.Resident.AgeYears.ToString("0")+" years · "+condition+"\n"+
            (group==null?"":f.Cultures[group.Situation.Band.Culture].Name+" · "+f.Languages[group.Situation.Band.Language].Name+" · "+f.Lineages[group.Situation.Band.Lineage].Name+"\n")+actor.CurrentActivity;
    }
    void ScheduleLivingQuery()
    {
        livingQueryAt=Time.unscaledTimeAsDouble+Math.Max(.05,2/Math.Max(1,CampTimeRate));var state=sourceWorld.Prehistory;var clock=LivingClock;var observer=Position;
        var physicalGroups=livingPeople.Values.Select(p=>p.GroupId).ToHashSet();
        var anchors=livingGroups.Values.Where(g=>g.Grounded).ToDictionary(g=>g.Situation.Band.Id,g=>g.Anchor);
        // Snapshot references already owned by live groups or the ordinary
        // street cache. A history publication can replace the planner's cheap
        // situations without making an established city's graph new work.
        var preparedCities=livingGroups.Values.Where(g=>g.Situation.Camp.StreetLayout!=null).ToDictionary(g=>g.Situation.Camp.Id,g=>(Anchor:g.Situation.Camp.LocalAnchor.Length>.5?g.Situation.Camp.LocalAnchor:g.Anchor,Layout:g.Situation.Camp.StreetLayout));
        lock(cityStreetLayouts)foreach(var cached in cityStreetLayouts)preparedCities[cached.Key]=(cached.Value.Anchor,cached.Value.Layout);
        long preferredCity=cityVisitWork!=null?cityVisitBand:(PlayerRules.Identity?.Group??0);
        var savedCampAnchors=LivingState.Camps.Where(c=>c.AbandonedCalendarDay<0).ToDictionary(c=>c.Site,c=>(c.Position,c.HasCityFoundingOffset,c.CityFoundingOffset));
        var residentPages=livingGroups.Values.ToDictionary(g=>g.Situation.Band.Id,g=>g.Residents);double campSeconds=Camp.SimulatedSeconds,planetRadius=frame.RadiusM;var naturalScatter=scatter;
        var blockedCities=livingGroups.Values.Where(g=>g.CityAdmissionBlocked).Select(g=>g.Situation.Band.Id).ToHashSet();
        double temperature=CurrentWeather.TemperatureC,rain=CurrentWeather.RainMmPerHour;
        var localCommunities=LivingState.Groups.Where(g=>g.Community!=null).ToDictionary(g=>g.Group,g=>g.Community.Copy());
        foreach(var g in LivingState.Groups)if(g.Travel?.HoldCalendarDay>=0)g.Travel.DelayCalendarDays=Math.Max(g.Travel.DelayCalendarDays,clock.CalendarDay-g.Travel.HoldCalendarDay);
        var localDelays=LivingState.Groups.Where(g=>g.Travel?.DelayCalendarDays>0).ToDictionary(g=>g.Group,g=>g.Travel.DelayCalendarDays);
        var observedNotableBands=ForagerNotablePeople.SignificantContributions(state.Foragers).Where(d=>d.Contributor!=null&&LivingState.Camps.Any(c=>c.Group==d.Contributor.LocalBand)).Select(d=>d.Contributor.LocalBand).Distinct().ToArray();
        livingWork=Task.Run(()=>
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();var packet=new LivingPacket{Groups=livingPlanner.Nearby(state,clock,observer,50000,localDelays,observedNotableBands:observedNotableBands),SolarDay=clock.SolarDays,Source=state};
            foreach(var group in packet.Groups)
            {
                // Cold saves have no LivingGroup yet. Recover the encountered
                // city's actual anchor before metadata-distance culling and
                // before reconstructing its fixed regional street candidate.
                if(group.Band.People>600&&savedCampAnchors.TryGetValue(group.Camp.Id,out var savedCity))
                {var savedAnchor=savedCity.Position;group.Camp.LocalAnchor=savedAnchor;group.Camp.HasCityFoundingOffset=savedCity.HasCityFoundingOffset;group.Camp.CityFoundingOffset=savedCity.CityFoundingOffset;group.Position=savedAnchor;group.DistanceToPlayerM=HumanLocalLife.Angle(observer,savedAnchor)*planetRadius;anchors[group.Band.Id]=savedAnchor;}
            }
            bool preparedNewCity=false;
            foreach(var group in packet.Groups.OrderBy(g=>g.Band.Id==preferredCity?0:1).ThenBy(g=>g.DistanceToPlayerM).ThenBy(g=>g.Band.Id))
            {
                if(closed)break;
                if(blockedCities.Contains(group.Band.Id))continue;
                foreach(var trace in livingPlanner.RecentCamps(group,clock))
                    if(HumanLocalLife.Angle(trace.Site.Position,observer)*sourceWorld.Recipe.RadiusKm*1000*clock.HorizontalScale<900)
                    {packet.Traces.Add(trace);if(!packet.Residents.ContainsKey(group.Band.Id))packet.Residents[group.Band.Id]=livingPlanner.Residents(group);}
                // Include the whole foraging catchment, not only the camp's
                // centre. A party can be encountered far from its shelter.
                if(group.DistanceToPlayerM>2400+group.Camp.SettlementRadiusM&&!physicalGroups.Contains(group.Band.Id))continue;
                if(group.Band.People>600&&group.Camp.StreetLayout==null)
                {
                    if(preparedCities.TryGetValue(group.Camp.Id,out var prepared))
                    {
                        var acceptedAnchor=anchors.TryGetValue(group.Band.Id,out var known)?known:group.Camp.LocalAnchor.Length>.5?group.Camp.LocalAnchor:group.Camp.Position;
                        if(HumanLocalLife.Angle(prepared.Anchor,acceptedAnchor)*planetRadius>=.01)
                        {packet.CityRecommendations[group.Band.Id]=prepared;continue;}
                        group.Camp.StreetLayout=prepared.Layout;group.Camp.LocalAnchor=prepared.Anchor;group.Camp.HasCityFoundingOffset=true;group.Camp.CityFoundingOffset=prepared.Layout.CentreOffset;group.Camp.SettlementRadiusM=prepared.Layout.Radius(group.Band.HouseholdSlotCount);
                    }
                    else
                    {
                        // Publish the nearest town's packet before planning
                        // every other town in its broad catchment. Deferred
                        // groups keep their cheap itineraries and existing
                        // residents; subsequent queries admit their skylines.
                        if(preparedNewCity)continue;
                        preparedNewCity=true;
                    }
                }
                ForagerBandSample residents;
                try{residents=livingPlanner.ResidentsNear(group,clock,observer,220,anchors.TryGetValue(group.Band.Id,out var anchor)?anchor:(V?)null);}
                catch(CityStreetAdmissionException rejected)
                {
                    if(group.Band.People<=600)throw;var rejectedAnchor=anchors.TryGetValue(group.Band.Id,out var knownAnchor)?knownAnchor:group.Camp.Position;
                    if(rejected is UrbanCityRecommendationException recommended)packet.CityRecommendations[group.Band.Id]=(recommended.Anchor,recommended.Layout);
                    else if(rejected is CityStreetCapacityException||rejected.Message.StartsWith("No supported initial city neighbourhood"))packet.CityCapacityFailures[group.Band.Id]=rejected.Message;
                    else packet.RejectedCityAnchors[group.Band.Id]=(rejectedAnchor,rejected.Message);continue;
                }
                ForagerCulture localCulture=null;
                if(localCommunities.TryGetValue(group.Band.Id,out var community)){residents=NpcCommunityRules.WithJoined(residents,community);localCulture=NpcCommunityRules.Culture(state.Foragers.Cultures[residents.Culture],community);group.WatchPolicy=community.Watch;}
                packet.Residents[group.Band.Id]=residents;
                if(group.Band.People>600&&(group.Camp.StreetLayout==null||naturalScatter==null))continue;
                if(group.Band.People>600&&group.Camp.LocalAnchor.Length>.5)anchors[group.Band.Id]=group.Camp.LocalAnchor;
                if(group.Band.People>600&&anchors.TryGetValue(group.Band.Id,out var centre)&&(!residentPages.TryGetValue(group.Band.Id,out var before)||!ReferenceEquals(before,residents)))
                {
                    var objects=HumanCampLayout.Create(group,residents,centre,planetRadius,sourceWorld.Recipe.Seed,campSeconds);packet.UrbanProjections[group.Band.Id]=objects;
                    foreach(ulong id in PrepareUrbanPageClearings(naturalScatter,objects,centre,planetRadius,terrain,clock.HorizontalScale,cancellation.Token))packet.UrbanClearings.Add(id);
                }
                packet.Activities[group.Band.Id]=residents.Members.Select(p=>livingPlanner.Activity(group,residents,p,clock,temperature,rain,localCulture)).ToArray();
            }
            packet.UrbanClearingIds=packet.UrbanClearings.ToArray();packet.Milliseconds=timer.Elapsed.TotalMilliseconds;return packet;
        });
    }
    void UpdateLivingHumans(bool stopped,float dt)
    {
        PollCityVisit();
        if(sourceWorld?.Prehistory==null||!Prehistory.Foraging(sourceWorld.Prehistory)||humanLibrary==null)return;
        UpdateUrbanClearings();
        if(livingPlanner==null)livingPlanner=new HumanLocalLife(sourceWorld,new Prehistory(sourceWorld),PrepareNativeCityStreets);
        if(livingWork!=null&&livingWork.IsCompleted)
        {
            var work=livingWork;livingWork=null;
            if(work.IsFaulted)Debug.LogException(work.Exception.GetBaseException());
            else if(!closed&&PrehistoryState.SameDomain(work.Result.Source,sourceWorld.Prehistory))livingPending=work.Result;
        }
        if(livingPending!=null&&CommitUrbanClearings(livingPending.UrbanClearingIds))
        {
            var packet=livingPending;livingPending=null;
            if(PrehistoryState.SameDomain(packet.Source,sourceWorld.Prehistory))
            {if(Math.Abs(PlayerRules.SolarDays-packet.SolarDay)*PlayerRules.Settings.RealMinutesPerDay*60>=5){packet.Activities.Clear();livingQueryAt=0;}ApplyLivingPacket(packet);}
        }
        UpdateUrbanBuildings();if(stopped)return;
        if(npcInitialSupplyQueue.Count>0){var pending=npcInitialSupplyQueue.Dequeue();if(Camp.Objects.Contains(pending)&&pending.NpcNeedsInitialStock)StageInitialNpcSupplies(pending);}
        UpdateCampClearing();
        UpdateLivingSites();
        UpdateLivingResources();
        UpdateNpcWaterworks();
        UpdateNpcAgriculture();UpdateNpcLivestock();
        if(Time.unscaledTimeAsDouble>=livingCampLifeAt)
        {livingCampLifeAt=Time.unscaledTimeAsDouble+.5;foreach(var group in livingGroups.Values)AdvanceLivingCampLife(group);foreach(var trace in livingTraces.Values)if(trace.CampLoaded)AdvanceLivingTrace(trace);}
        if(livingWork==null&&livingPending==null&&Time.unscaledTimeAsDouble>=livingQueryAt)ScheduleLivingQuery();
        long started=System.Diagnostics.Stopwatch.GetTimestamp();
        foreach(var group in livingOrdered)
        {
            if(group.Residents==null||LivingCampDistance(group)>2400+group.Situation.Camp.SettlementRadiusM)continue;
            if(group.CityAdmissionBlocked)continue;
            if(!group.Grounded&&group.Situation.Phase!=HumanCampPhase.Travelling)
            {
                if(TryLivingCampGround(group,out var anchor)){group.Anchor=anchor;group.Grounded=true;}
                if(ElapsedHumanMs(started)>1.5)break;
            }
            if(group.Grounded&&(!group.CampLoaded||group.CampPageDirty&&Time.unscaledTimeAsDouble>=group.CampPageRetryAt)&&HumanDistance(group.Anchor,Position)<700+group.Situation.Camp.SettlementRadiusM)
            {LoadLivingCamp(group);if(ElapsedHumanMs(started)>1.5)break;}
            // A sleep/time jump can invalidate an old travel plan before its
            // replacement packet arrives. Do not instantiate new residents at
            // those stale positions, or before a settled camp is validated.
            if(npcCampCatchUps.ContainsKey(group.Situation.Band.Id))continue;
            if(group.Activities==null||Math.Abs(PlayerRules.SolarDays-group.PlannedSolarDay)*PlayerRules.Settings.RealMinutesPerDay*60>=5||!group.Grounded&&group.Situation.Phase!=HumanCampPhase.Travelling)continue;
            foreach(var activity in group.Activities)
            {
                if(livingPeople.ContainsKey(activity.Person)||PlayerRules.Identity?.Person.Id==activity.Person)continue;
                if(TryCreateScheduledHuman(group,activity))break;
            }
            if(ElapsedHumanMs(started)>1.5)break;
        }
        retiredLivingPeople.Clear();foreach(var actor in livingPeople.Values)
        {
            double keepRange=livingGroups.TryGetValue(actor.GroupId,out var home)&&home.Situation.Band.People>600?350:1100;
            if(HumanDistance(actor.Planet,Position)<keepRange&&livingGroups.ContainsKey(actor.GroupId))continue;
            retiredLivingPeople.Add(actor);
        }
        foreach(var actor in retiredLivingPeople){CaptureLivingPerson(actor);DestroyHuman(actor);humanNpcs.Remove(actor);livingPeople.Remove(actor.ResidentId);}
        foreach(var group in livingOrdered)if(group.CampLoaded&&HumanDistance(group.Anchor,Position)>1400+group.Situation.Camp.SettlementRadiusM)UnloadLivingCamp(group);
        if(ElapsedHumanMs(started)<1.5)foreach(var trace in livingTraces.Values)
        {
            if(trace.CampLoaded&&HumanDistance(trace.Anchor,Position)>400)UnloadLivingCamp(trace);
            if(trace.CampLoaded||HumanDistance(trace.Situation.Camp.Position,Position)>250)continue;
            if(!trace.Grounded&&TryLivingCampGround(trace,out var anchor)){trace.Grounded=true;trace.Anchor=anchor;}
            if(trace.Grounded)LoadLivingTrace(trace);
            if(ElapsedHumanMs(started)>1.5)break;
        }
    }
    bool TryCreateScheduledHuman(LivingGroup group,HumanActivitySample activity)
    {
        // Birth-only predicates must not allocate while scanning the schedules
        // of residents who already exist in the physical scene.
        var memory=LivingState.People.FirstOrDefault(p=>p.Person==activity.Person);if(memory?.Dead==true)return false;
        var person=group.Residents.Members.First(p=>p.Id==activity.Person);
        V point=LivingPosition(group,activity.Position);
        if(group.Situation.Phase!=HumanCampPhase.Travelling&&memory?.Inventory!=null&&memory.Inventory.Items.Any(p=>p.CampMaterial==group.Situation.Band.Id&&memory.Inventory.Carried(p)))
        {
            // Unloaded travellers carrying the roof must arrive with it before
            // their analytic outing starts. Never reposition a visible actor.
            TerrainHandoff.Coordinates(frame,group.Anchor,out double ax,out double az);var offset=HumanCampLayout.HouseholdOffset(group.Residents,person.Household,group.Situation.Camp,sourceWorld.Recipe.Seed);
            point=frame.Position(ax+offset.X,az+offset.Z);
        }
        if(HumanDistance(point,Position)>(group.Situation.Band.People>600?240:650))return false;
        HumanActor displaced=null;
        if(group.Situation.Band.People>600&&livingPeople.Count>=96)
        {
            // An actual nearby officeholder must not be permanently excluded
            // by household-array order. Retire one farther ordinary actor,
            // preserving their normal memory and the same physical actor cap.
            var f=sourceWorld.Prehistory.Foragers;double years=LivingClock.Years;
            if(ForagerNotablePeople.AtBand(f,group.Situation.Band.Id,years)?.LocalPersonId!=activity.Person&&ForagerNotablePeople.ContributorAtBand(f,group.Situation.Band.Id,years,activity.Person)==null)return false;
            displaced=livingPeople.Values.Where(a=>a.Health>0&&a.ResidentId!=activity.Person&&ForagerNotablePeople.AtBand(f,a.GroupId,years)?.LocalPersonId!=a.ResidentId&&ForagerNotablePeople.ContributorAtBand(f,a.GroupId,years,a.ResidentId)==null).OrderByDescending(a=>HumanDistance(a.Planet,Position)).FirstOrDefault();
            if(displaced==null)return false;
        }
        if(!CreateLivingHuman(group,person,activity,point,memory))return false;
        if(displaced!=null){CaptureLivingPerson(displaced);DestroyHuman(displaced);humanNpcs.Remove(displaced);livingPeople.Remove(displaced.ResidentId);}
        return true;
    }
    static double ElapsedHumanMs(long start)=>(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000d/System.Diagnostics.Stopwatch.Frequency;
    double HumanDistance(V a,V b)=>HumanLocalLife.Angle(a,b)*sourceWorld.Recipe.RadiusKm*1000*HorizontalScale;
    double LivingCampDistance(LivingGroup group)=>HumanDistance(group.CityRecommendedAnchor??(group.Grounded?group.Anchor:group.Situation.Camp.LocalAnchor.Length>.5?group.Situation.Camp.LocalAnchor:group.Situation.Camp.Position),Position);
    V LivingPosition(LivingGroup group,V point)
    {
        if(group.Situation.Band.People>600&&group.Situation.Camp.LocalAnchor.Length>.5)return point;
        // Terrain validation translates the complete camp and its household
        // layout together; it never pulls the ground toward a candidate site.
        if(!group.Grounded||group.Situation.Phase==HumanCampPhase.Travelling)return point;
        return (point+group.Anchor-group.Situation.Camp.Position).Unit;
    }
    void ApplyLivingPacket(LivingPacket packet)
    {
        if(!CommitUrbanClearings(packet.UrbanClearingIds)){livingPending=packet;return;}
        livingLastMs=packet.Milliseconds;var present=new HashSet<long>();
        foreach(var situation in packet.Groups)
        {
            long id=situation.Band.Id;present.Add(id);
            if(!livingGroups.TryGetValue(id,out var group))livingGroups[id]=group=new LivingGroup{Situation=situation,Anchor=situation.Camp.Position};
            if(packet.CityCapacityFailures.TryGetValue(id,out var capacityFailure))
            {
                group.CityAdmissionBlocked=true;group.CityAdmissionFailure=capacityFailure;group.GroundRejectReason=capacityFailure;group.Grounded=false;group.Activities=null;
                Debug.LogError("City cannot be admitted: "+situation.Band.Name+": "+capacityFailure);continue;
            }
            if(packet.CityRecommendations.TryGetValue(id,out var recommendation))
            {
                if(group.CampLoaded||LivingState.Camps.Any(c=>c.Site==situation.Camp.Id))throw new InvalidOperationException("An established city's deterministic public centre changed.");
                group.Situation=situation;group.Anchor=recommendation.Anchor;group.CityRecommendedAnchor=null;group.CityRecommendedLayout=null;situation.Camp.LocalAnchor=recommendation.Anchor;situation.Camp.StreetLayout=recommendation.Layout;situation.Camp.HasCityFoundingOffset=true;situation.Camp.CityFoundingOffset=recommendation.Layout.CentreOffset;situation.Camp.SettlementRadiusM=recommendation.Layout.Radius(situation.Band.HouseholdSlotCount);group.Grounded=true;group.UrbanPageReady=false;group.Activities=null;group.SiteSurvey=null;group.GroundRejectReason="supported initial neighbourhood; individual houses validate locally";livingQueryAt=0;
                Debug.Log("City prepared public centre: "+situation.Band.Name+" frontages="+recommendation.Layout.Parcels.Length+" metadataOffset="+recommendation.Layout.CentreOffset.Length.ToString("0.0")+"m.");continue;
            }
            if(packet.RejectedCityAnchors.TryGetValue(id,out var rejected)&&group.Grounded&&HumanDistance(group.Anchor,rejected.Anchor)<.01)
            {
                // A dry public square is not sufficient city admission. Keep
                // the same source identity and resume its existing local search;
                // no houses or historical clearings have been published yet.
                if(group.CampLoaded||LivingState.Camps.Any(c=>c.Site==situation.Camp.Id))throw new InvalidOperationException("An established city's street capacity changed: "+rejected.Reason);
                group.Grounded=false;group.UrbanPageReady=false;group.UrbanProjection=null;group.Activities=null;group.LastSeen=Time.unscaledTimeAsDouble;livingQueryAt=0;
                Debug.Log("City anchor rejected for "+situation.Band.Name+" at attempt "+group.PlacementAttempt+": "+rejected.Reason);continue;
            }
            var previousPhase=group.Situation.Phase;
            if(HoldNpcCampDeparture(group,situation))
            {
                group.LastSeen=Time.unscaledTimeAsDouble;group.PlannedSolarDay=packet.SolarDay;
                // The local packing hold also holds the actors' schedules.
                // Do not leave children/foragers following a stale destination
                // while their actual family is still dismantling this camp.
                foreach(var actor in livingPeople.Values.Where(p=>p.GroupId==id&&p.Resident.AgeYears>=3))
                    actor.Routine=new HumanActivitySample{Person=actor.ResidentId,Group=id,Activity=actor.Resident.AgeYears>=12?HumanActivity.PackCamp:HumanActivity.Play,Role=actor.Resident.AgeYears>=12?"PackCamp":"PlayMakeBelieve",Position=group.Situation.Camp.Position,Destination=group.Situation.Camp.Position};
                continue;
            }
            if(group.Situation.Camp.Id!=situation.Camp.Id||situation.Phase==HumanCampPhase.Travelling&&group.CampLoaded)
            {UnloadLivingCamp(group,true);group.Grounded=false;group.PlacementAttempt=0;group.Resources=null;group.SiteSurvey=null;group.SiteSurveyRadius=200;group.FarmCandidate=null;group.FarmSeed=null;group.FarmOutline=null;group.FarmField=default;group.Anchor=situation.Camp.Position;}
            group.Situation=situation;group.LastSeen=Time.unscaledTimeAsDouble;group.PlannedSolarDay=packet.SolarDay;
            if(packet.Residents.TryGetValue(id,out var residents))
            {
                if(situation.Band.People>600&&group.Residents!=residents)
                {
                    var before=group.Residents?.Members.Select(p=>p.Household).Distinct().OrderBy(h=>h).ToArray()??Array.Empty<long>();
                    if(!before.SequenceEqual(residents.Members.Select(p=>p.Household).Distinct().OrderBy(h=>h))){group.CampPageDirty=true;group.UrbanProjection=null;}
                }
                group.Residents=residents;if(packet.Activities.TryGetValue(id,out var activities))
                {
                    long office=ForagerNotablePeople.AtBand(sourceWorld.Prehistory.Foragers,id,LivingClock.Years)?.LocalPersonId??0;
                    var credited=ForagerNotablePeople.ContributorsAtBand(sourceWorld.Prehistory.Foragers,id,LivingClock.Years).Select(p=>p.LocalPersonId).ToArray();
                    group.Activities=situation.Band.People>600?activities.OrderBy(a=>a.Person==office?0:credited.Contains(a.Person)?1:2).ThenBy(a=>HumanDistance(LivingPosition(group,a.Position),Position)).ToArray():activities;
                }
                if(packet.UrbanProjections.TryGetValue(id,out var projection)){group.UrbanProjection=projection;group.UrbanPageReady=true;}
            }
            if(group.CampLoaded&&(situation.Phase==HumanCampPhase.SettingUp||situation.Phase==HumanCampPhase.Packing||previousPhase==HumanCampPhase.SettingUp&&situation.Phase==HumanCampPhase.Occupied))UpdateLivingCampConstruction(group);
            foreach(var actor in livingPeople.Values.Where(p=>p.GroupId==id))
            {
                actor.Routine=group.Activities?.FirstOrDefault(a=>a.Person==actor.ResidentId)??actor.Routine;
                actor.Resident=group.Residents?.Members.FirstOrDefault(p=>p.Id==actor.ResidentId)??actor.Resident;
            }
        }
        foreach(var id in livingGroups.Keys.Where(id=>!present.Contains(id)).ToArray())
        {UnloadLivingCamp(livingGroups[id]);livingGroups.Remove(id);}
        var traceIds=new HashSet<long>();
        foreach(var trace in packet.Traces)
        {
            // This packet may have predicted departure before the local work
            // hold above kept the band packing. A current camp cannot also be
            // owned by an abandoned-site renderer or its retirement path.
            if(livingGroups.TryGetValue(trace.Group,out var occupant)&&occupant.Situation.Phase!=HumanCampPhase.Travelling&&occupant.Situation.Camp.Id==trace.Site.Id)continue;
            traceIds.Add(trace.Site.Id);if(livingTraces.TryGetValue(trace.Site.Id,out var oldTrace)){oldTrace.TraceAge=trace.AgeSolarDays;continue;}
            var source=packet.Groups.First(g=>g.Band.Id==trace.Group);
            packet.Residents.TryGetValue(trace.Group,out var traceResidents);
            livingTraces[trace.Site.Id]=new LivingGroup{TraceOnly=true,TraceAge=trace.AgeSolarDays,Residents=traceResidents,Situation=new HumanGroupSituation{Band=source.Band,Camp=trace.Site,Position=trace.Site.Position,DepartureDay=trace.AbandonedCalendarDay,Phase=HumanCampPhase.Travelling}};
        }
        foreach(var id in livingTraces.Keys.Where(id=>!traceIds.Contains(id)).ToArray())
        {
            var trace=livingTraces[id];bool occupied=livingGroups.TryGetValue(trace.Situation.Band.Id,out var occupant)&&occupant.CampLoaded&&occupant.Situation.Phase!=HumanCampPhase.Travelling&&occupant.Situation.Camp.Id==id;
            if(!occupied)UnloadLivingCamp(trace);livingTraces.Remove(id);
        }
        livingOrdered=livingGroups.Values.OrderBy(g=>g.Situation.DistanceToPlayerM).ToArray();
    }
    bool TryLivingCampGround(LivingGroup group,out V anchor)
    {
        var memory=LivingState.Camps.FirstOrDefault(c=>c.Site==group.Situation.Camp.Id);
        if(memory!=null){anchor=memory.Position;group.GroundRejectReason="accepted saved site";return true;}
        if(group.Situation.Band.People>600&&group.Situation.Camp.StreetLayout?.LocalTerrainAdmission==true)
        {anchor=group.Situation.Camp.LocalAnchor.Length>.5?group.Situation.Camp.LocalAnchor:group.Situation.Camp.Position;group.GroundRejectReason="fixed city anchor; actual house footings validate individually";return true;}
        anchor=default;bool recommended=group.CityRecommendedAnchor.HasValue;var at=group.CityRecommendedAnchor??group.Situation.Camp.Position;TerrainHandoff.Coordinates(frame,at,out double cx,out double cz);
        if(group.SiteSurvey==null||group.SiteSurvey.ProjectionFrame!=frame){group.GroundRejectReason="awaiting current-chart solid survey";return false;}
        if(group.FarmCandidate.HasValue)
        {
            var candidate=group.FarmCandidate.Value;
            if(TryNpcFarmAccess(group,candidate,out var field)){group.FarmField=field;group.FarmCandidate=null;group.FarmSeed=null;anchor=candidate;return true;}
            if(group.FarmProbe<24)return false;
            group.FarmCandidate=null;group.FarmSeed=null;
            // Continue the existing spatial search after all field positions
            // fail. Never retry one unsuitable village anchor indefinitely.
        }
        // Stable expanding search, resumed across frames. Dry, modest slopes
        // and room for the household ring are required before a camp appears.
        long searchStarted=System.Diagnostics.Stopwatch.GetTimestamp();
        for(int step=0;step<(recommended?1:16)&&(step==0||ElapsedHumanMs(searchStarted)<.35);step++)
        {
            int attempt=recommended?0:group.PlacementAttempt++;double bearing=attempt*2.399963229728653;
            // Town candidates follow their actual square's scale so nearby
            // clearings are sampled. Farms retain their wider field-scale stride.
            double stride=group.Situation.Band.People>600?Math.Max(7,Math.Min(16,group.SiteSurvey.FootprintRadius*.5)):NpcNeedsFarmAccess(group)?Math.Max(16,Math.Min(28,Math.Sqrt(group.FarmOutline?.Area??1600)*.5)):7;
            double range=attempt==0?0:Math.Sqrt(attempt)*stride;
            if(range+group.SiteSurvey.FootprintRadius+10>group.SiteSurvey.Radius)
            {group.GroundRejectReason=group.SiteSurveyRadius<1200?"expanding solid survey":"solid survey search radius exhausted";if(group.SiteSurveyRadius<1200){group.SiteSurveyRadius=Math.Min(1200,group.SiteSurveyRadius*2);group.SiteSurvey=null;}if(!recommended)group.PlacementAttempt--;return false;}
            double x=cx+Math.Sin(bearing)*range,z=cz+Math.Cos(bearing)*range;var position=frame.Position(x,z);
            if(!LivingSiteClear(group,x,z)){group.GroundRejectedSolid++;group.GroundRejectReason="solid overlaps surveyed occupied footprint";continue;}
            double center=VisibleGround(x,z,double.NaN);if(double.IsNaN(center)){group.GroundMissingTerrain++;group.GroundRejectReason="candidate terrain not resident";if(!recommended)group.PlacementAttempt--;return false;}
            var sample=walkingPatch.Geometry(position);
            if(LivingSiteWet(sample)){group.GroundRejectedWater++;group.GroundRejectReason="candidate intersects actual water footprint";continue;}
            double drawnCenterElevation=frame.ElevationFromSurfaceY(position,center);
            double spread=0;bool suitable=true;
            double campRadius=group.SiteSurvey?.FootprintRadius??16;
            if(group.Situation.Band.People>600)
            {
                // Admit the actual surveyed square, not an unrelated circle
                // extending past its occupied corners into adjacent terrain.
                foreach(var shape in group.SiteSurvey.Shapes)
                {
                    for(int ix=-1;ix<=1&&suitable;ix++)for(int iz=-1;iz<=1;iz++)
                    {
                        double localX=ix*shape.Width*.5,localZ=iz*shape.Depth*.5;
                        double px=x+shape.X+localX*shape.Cos+localZ*shape.Sin,pz=z+shape.Z+localZ*shape.Cos-localX*shape.Sin;
                        var edgePosition=frame.Position(px,pz);var edge=walkingPatch.Geometry(edgePosition);double h=VisibleGround(px,pz,double.NaN,out int drawnLevel);
                        if(double.IsNaN(h)){group.GroundMissingTerrain++;group.GroundRejectReason="occupied footing terrain not resident";suitable=false;break;}
                        if(LivingSiteWet(edge)){group.GroundRejectedWater++;group.GroundRejectReason="occupied footing intersects actual water footprint";suitable=false;break;}
                        // The planner admits radial elevations. Raw chart-Y
                        // also contains globe curvature, which must not change
                        // this same physical footing limit after travelling.
                        double canonicalDelta=edge.ElevationM-sample.ElevationM,drawnElevationDelta=frame.ElevationFromSurfaceY(edgePosition,h)-drawnCenterElevation;spread=Math.Max(spread,Math.Abs(drawnElevationDelta));
                        if(Math.Abs(drawnElevationDelta)>2.7||Math.Abs(canonicalDelta)>2.7){group.GroundRejectedSlope++;group.GroundRejectReason="occupied footing exceeds 2.7m spread: canonical="+canonicalDelta.ToString("F3")+" drawnElevation="+drawnElevationDelta.ToString("F3")+" rawFrame="+(h-center).ToString("F3")+" level="+drawnLevel; suitable=false;break;}
                    }
                    if(!suitable)break;
                }
            }
            else for(int k=0;k<8;k++)
            {
                double a=k*Math.PI/4,px=x+Math.Sin(a)*campRadius,pz=z+Math.Cos(a)*campRadius;var edge=walkingPatch.Geometry(frame.Position(px,pz));
                double h=VisibleGround(px,pz,double.NaN);spread=Math.Max(spread,Math.Abs(h-center));
                if(double.IsNaN(h)){group.GroundMissingTerrain++;group.GroundRejectReason="camp edge terrain not resident";suitable=false;break;}
                if(edge.Underwater){group.GroundRejectedWater++;group.GroundRejectReason="camp edge intersects actual water footprint";suitable=false;break;}
                if(Math.Abs(h-center)>2.7){group.GroundRejectedSlope++;group.GroundRejectReason="camp edge exceeds 2.7m height spread";suitable=false;break;}
            }
            if(!suitable)continue;
            if(NpcNeedsFarmAccess(group))
            {
                if(!BeginNpcFarmAccess(group,position))continue;
                return false;
            }
            anchor=position;group.GroundRejectReason="accepted occupied footprint";
            if(recommended)
            {group.Situation.Camp.StreetLayout=group.CityRecommendedLayout;group.Situation.Camp.LocalAnchor=position;group.Situation.Camp.SettlementRadiusM=group.CityRecommendedLayout.Radius(group.Situation.Band.HouseholdSlotCount);group.CityRecommendedAnchor=null;group.CityRecommendedLayout=null;}
            return true;
        }
        // No unsafe fallback after a fixed attempt count. The next frame
        // continues searching rather than placing houses under water/on cliffs.
        return false;
    }
    static bool LivingSiteWet(LocalTerrainSample sample)
        =>sample.Underwater||sample.WaterMaskM>=0&&!double.IsNaN(sample.WaterSurfaceM)&&sample.WaterSurfaceM>sample.ElevationM-.15;
    void LoadLivingCamp(LivingGroup group)
    {
        if(group.Situation.Band.People>600){LoadUrbanCamp(group);return;}
        if(npcCampCatchUps.TryGetValue(group.Situation.Band.Id,out var pending)&&!pending.Work.IsCompleted)return;
        var memory=LivingState.Camps.FirstOrDefault(c=>c.Site==group.Situation.Camp.Id);
        // Age the stored structure before a returning crew fits new material.
        // Otherwise a freshly replaced cover inherits the entire old absence.
        if(memory!=null&&!Camp.Objects.Any(c=>c.NpcSite==memory.Site&&c.NpcGroup==memory.Group))
            foreach(var stored in memory.Objects)WeatherNpcCampObject(group,stored);
        if(memory!=null&&memory.AbandonedCalendarDay>=0&&group.Situation.ArrivalDay>memory.AbandonedCalendarDay)
        {
            foreach(var old in Camp.Objects.Where(c=>c.NpcSite==memory.Site&&c.NpcGroup==memory.Group).ToArray()){InvalidateCampVisual(old);Camp.Objects.Remove(old);}
            memory.Disturbed=true;memory.AbandonedCalendarDay=-1;memory.LastDecayCalendarDay=-1;
        }
        var existing=Camp.Objects.Where(c=>c.NpcSite==group.Situation.Camp.Id&&c.NpcGroup==group.Situation.Band.Id).ToArray();
        bool newStock=NpcGroupRecord(group.Situation.Band.Id).Travel?.RebuildRequired!=true&&!LivingState.Camps.Any(c=>c.Group==group.Situation.Band.Id&&c.Site!=group.Situation.Camp.Id);
        var objects=existing.Length>0?existing:memory!=null&&memory.Disturbed?memory.Objects.Select(o=>o.Copy()).ToArray():HumanCampLayout.Create(group.Situation,group.Residents,group.Anchor,frame.RadiusM,sourceWorld.Recipe.Seed,Camp.SimulatedSeconds,newStock);
        if(memory==null&&!newStock)foreach(var obj in objects)obj.WeatheredThroughCalendarDay=LivingClock.CalendarDay;
        // An unvisited occupied permanent base has ongoing prior maintenance,
        // not materials that have survived unchanged since the band's founding.
        // Once encountered, its actual per-component exposure is retained.
        if(memory==null&&newStock&&group.Situation.PermanentBase)
            foreach(var obj in objects)obj.WeatheredThroughCalendarDay=Math.Max(obj.WeatheredThroughCalendarDay,LivingClock.CalendarDay-7-53*Rng.Value(sourceWorld.Recipe.Seed,"occupied-camp-maintenance",unchecked((int)obj.NpcHousehold^(int)obj.NpcSite)));
        foreach(var obj in objects)if(ShelterSurveyMissing(obj.Blueprint)&&!SurveyLivingShelter(obj,!newStock))return;
        if(!PrepareUnobservedNpcCamp(group,ref objects))return;
        foreach(var obj in objects)if(ShelterSurveyMissing(obj.Blueprint)&&!SurveyLivingShelter(obj,!newStock))return;
        foreach(var obj in objects)
        {
            if(Camp.Objects.Any(c=>c.Id==obj.Id))continue;
            WeatherNpcCampObject(group,obj);
            CatchUpNpcHearth(obj);obj.LastSimulatedSeconds=Camp.SimulatedSeconds;Camp.Objects.Add(obj);
            if(newStock&&existing.Length==0&&memory==null&&group.Situation.Phase==HumanCampPhase.SettingUp&&obj.Blueprint!=null)obj.NpcNeedsInitialStock=true;
            if(obj.NpcNeedsInitialStock)npcInitialSupplyQueue.Enqueue(obj);
        }
        group.CampLoaded=true;ConfigureNpcWaterworks(group,memory==null,newStock);
        ConfigureNpcAgriculture(group,memory==null,newStock);ConfigureNpcLivestock(group,memory==null,newStock);
    }
    void LoadUrbanCamp(LivingGroup group)
    {
        if(group.Situation.Camp.StreetLayout==null||!group.UrbanPageReady)return;
        if(group.CampLoaded)StoreLivingCamp(group);
        var memory=LivingState.Camps.FirstOrDefault(c=>c.Site==group.Situation.Camp.Id);
        var saved=memory?.Objects.ToDictionary(o=>o.Id)??new Dictionary<string,CampObject>();
        var known=memory?.ProjectedObjectIds.ToHashSet()??new HashSet<string>();
        var projected=group.UrbanProjection??(group.UrbanProjection=HumanCampLayout.Create(group.Situation,group.Residents,group.Anchor,frame.RadiusM,sourceWorld.Recipe.Seed,Camp.SimulatedSeconds));
        var desired=projected.Select(o=>o.Id).ToHashSet();
        foreach(var obj in Camp.Objects.Where(o=>o.NpcGroup==group.Situation.Band.Id&&o.NpcSite==group.Situation.Camp.Id&&!desired.Contains(o.Id)).ToArray())
        {InvalidateCampVisual(obj);Camp.Objects.Remove(obj);npcCampGeometry.Remove(obj.Id);}
        group.UrbanObjectIds.Clear();
        var pendingHouseholds=new HashSet<long>();var rejectedHouseholds=new HashSet<long>();
        foreach(var source in projected)
        {
            if(source.Blueprint==null&&pendingHouseholds.Contains(source.NpcHousehold))continue;
            if(source.Blueprint==null&&rejectedHouseholds.Contains(source.NpcHousehold)){group.UrbanObjectIds.Add(source.Id);continue;}
            var existing=Camp.Objects.FirstOrDefault(o=>o.Id==source.Id);
            if(existing!=null){UpdateUrbanHouseholdOwner(existing,source.NpcHousehold);group.UrbanObjectIds.Add(source.Id);continue;}
            if(known.Contains(source.Id)&&!saved.ContainsKey(source.Id)){group.UrbanObjectIds.Add(source.Id);continue;}
            var obj=saved.TryGetValue(source.Id,out var stored)?stored.Copy():source;bool suitable=true;
            UpdateUrbanHouseholdOwner(obj,source.NpcHousehold);
            if(obj.Blueprint!=null&&!UrbanHouseGroundReady(obj,out suitable)){if(obj.NpcHousehold!=0)pendingHouseholds.Add(obj.NpcHousehold);continue;}
            if(!suitable){group.UrbanObjectIds.Add(obj.Id);if(obj.NpcHousehold!=0)rejectedHouseholds.Add(obj.NpcHousehold);continue;}
            if(ShelterSurveyMissing(obj.Blueprint)&&!SurveyLivingShelter(obj,saved.ContainsKey(obj.Id))){if(obj.NpcHousehold!=0)pendingHouseholds.Add(obj.NpcHousehold);continue;}
            group.UrbanObjectIds.Add(obj.Id);
            WeatherNpcCampObject(group,obj);CatchUpNpcHearth(obj);obj.LastSimulatedSeconds=Camp.SimulatedSeconds;Camp.Objects.Add(obj);
        }
        group.CampLoaded=true;group.CampPageDirty=group.UrbanObjectIds.Count<projected.Length;
        group.CampPageRetryAt=Time.unscaledTimeAsDouble+.5;
    }
    static void UpdateUrbanHouseholdOwner(CampObject obj,long household)
    {if(household==0)return;obj.NpcHousehold=household;foreach(var material in obj.OwnedMaterials())material.OwnerHousehold=household;}
    bool UrbanHouseGroundReady(CampObject obj,out bool suitable)
    {
        suitable=true;var plan=obj.Blueprint;TerrainHandoff.Coordinates(frame,obj.Position,out double x,out double z);
        double center=VisibleGround(x,z,double.NaN);if(double.IsNaN(center))return false;
        var middle=walkingPatch.Sample(obj.Position);double canonicalCenter=frame.SurfaceY(obj.Position,middle.ElevationM);
        if(Math.Abs(center-canonicalCenter)>.35)return false;
        double yaw=obj.Heading*Math.PI/180;
        for(int i=0;i<3;i++)for(int j=0;j<3;j++)
        {
            double east=(i-1)*plan.WidthM*.5,north=(j-1)*plan.DepthM*.5,px=x+east*Math.Cos(yaw)+north*Math.Sin(yaw),pz=z+north*Math.Cos(yaw)-east*Math.Sin(yaw);
            double floor=VisibleGround(px,pz,double.NaN);if(double.IsNaN(floor))return false;
            var point=frame.Position(px,pz);var sample=walkingPatch.Sample(point);
            // A coarse drawn patch is still pending, even when its apparent
            // slope is usable. Do not cache a civic/home floor survey that will
            // float after that patch refines to its actual canonical surface.
            if(Math.Abs(floor-frame.SurfaceY(point,sample.ElevationM))>.35)return false;
            if(sample.Underwater||!double.IsNaN(sample.WaterSurfaceM)&&sample.WaterSurfaceM>sample.ElevationM-.15||Math.Abs(sample.ElevationM-middle.ElevationM)>1.8){suitable=false;return true;}
            if(Math.Abs(floor-center)>1.8)return false;
        }
        if(PermanentDwellings.Design(plan.Design))
        {
            var outer=PermanentDwellings.EntranceRampOuter(plan);
            bool Ready(V corner)
            {
                double px=x+corner.X*Math.Cos(yaw)+corner.Z*Math.Sin(yaw),pz=z+corner.Z*Math.Cos(yaw)-corner.X*Math.Sin(yaw);
                double ground=VisibleGround(px,pz,double.NaN);if(!double.IsFinite(ground))return false;
                var point=frame.Position(px,pz);return Math.Abs(ground-frame.SurfaceY(point,walkingPatch.Sample(point).ElevationM))<=.35;
            }
            if(!Ready(outer.Left)||!Ready(outer.Right))return false;
        }
        return true;
    }
    void UpdateLivingCampConstruction(LivingGroup group)
    {
        // Existing parts are changed only by a worker at the actual structure.
        // Progress on the broad itinerary is not a source of free materials.
    }
    static bool ShelterSurveyMissing(CampBlueprint plan)=>plan!=null&&(plan.FloorHeights==null||PermanentDwellings.Design(plan.Design)&&plan.EntranceGroundHeights==null);
    bool TrySurveyEntranceGround(CampBlueprint plan,double x,double z,double floor,double yaw,out double[] heights)
    {
        heights=null;if(!double.IsFinite(floor))return false;
        var outer=PermanentDwellings.EntranceRampOuter(plan);double cos=Math.Cos(yaw),sin=Math.Sin(yaw);
        double At(V point)=>VisibleGround(x+point.X*cos+point.Z*sin,z+point.Z*cos-point.X*sin,double.NaN);
        double left=At(outer.Left),right=At(outer.Right);if(!double.IsFinite(left)||!double.IsFinite(right))return false;
        heights=new[]{left-floor,right-floor};return true;
    }
    bool SurveyLivingShelter(CampObject obj,bool preserveMaterials=false)
    {
        var plan=obj.Blueprint;
        TerrainHandoff.Coordinates(frame,obj.Position,out double x,out double z);double floor=VisibleGround(x,z,double.NaN);if(!double.IsFinite(floor))return false;
        var heights=new double[9];double[] entrance=null;
        double yaw=obj.Heading*Math.PI/180;
        for(int i=0;i<3;i++)for(int j=0;j<3;j++)
        {double east=(i-1)*plan.WidthM*.5,north=(j-1)*plan.DepthM*.5,ground=VisibleGround(x+east*Math.Cos(yaw)+north*Math.Sin(yaw),z+north*Math.Cos(yaw)-east*Math.Sin(yaw),double.NaN);if(!double.IsFinite(ground))return false;heights[i*3+j]=Math.Max(-1.9,Math.Min(1.9,ground-floor));}
        if(PermanentDwellings.Design(plan.Design)&&!TrySurveyEntranceGround(plan,x,z,floor,yaw,out entrance))return false;
        // No blueprint, material or work mutation occurs until every required
        // indoor/exterior sample is resident. Missing ground is normal paging.
        double completion=plan.Parts.Sum(p=>p.WorkSeconds)/Math.Max(1,CampBlueprints.Components(plan).Sum(c=>c.Seconds));
        if(entrance!=null)plan.EntranceGroundHeights=entrance;
        if(preserveMaterials)plan.FloorHeights=heights;else HumanCampLayout.FitShelter(obj,heights,completion);
        plan.Revision++;return true;
    }
    void UnloadLivingCamp(LivingGroup group,bool abandoned=false)
    {
        if(!group.CampLoaded)return;
        group.TenderDuty=null;group.TendedFire=null;
        var localTravel=LivingState.Groups.FirstOrDefault(g=>g.Group==group.Situation.Band.Id)?.Travel;
        if(localTravel?.HoldCalendarDay>=0&&!abandoned){localTravel.DelayCalendarDays=Math.Max(localTravel.DelayCalendarDays,LivingClock.CalendarDay-localTravel.HoldCalendarDay);localTravel.HoldCalendarDay=-1;}
        StoreLivingCamp(group);
        if(abandoned)
        {
            var memory=LivingState.Camps.First(c=>c.Site==group.Situation.Camp.Id);memory.AbandonedCalendarDay=LivingClock.CalendarDay;
            // Uncarried frames, roofing and disturbed bedding remain at this site.
            // Leaving does not instantly extinguish the fire or delete its wood.
            // Analytic catch-up consumes its finite remaining fuel when revisited.
        }
        foreach(var obj in Camp.Objects.Where(c=>c.NpcSite==group.Situation.Camp.Id&&c.NpcGroup==group.Situation.Band.Id).ToArray())
        {InvalidateCampVisual(obj);Camp.Objects.Remove(obj);npcCampGeometry.Remove(obj.Id);}group.CampLoaded=false;
    }
    void LoadLivingTrace(LivingGroup group)
    {
        var memory=LivingState.Camps.FirstOrDefault(c=>c.Site==group.Situation.Camp.Id);
        if(memory!=null)
        {
            if(memory.AbandonedCalendarDay<0)memory.AbandonedCalendarDay=group.Situation.DepartureDay;
            foreach(var obj in memory.Objects)
                if(!Camp.Objects.Any(c=>c.Id==obj.Id)){var copy=obj.Copy();CatchUpNpcHearth(copy);copy.LastSimulatedSeconds=Camp.SimulatedSeconds;Camp.Objects.Add(copy);}
        }
        else if(group.Residents!=null)
        {
            var past=new HumanGroupSituation{Band=group.Situation.Band,Camp=group.Situation.Camp,Phase=HumanCampPhase.Occupied,LocalHour=12};
            var objects=HumanCampLayout.Create(past,group.Residents,group.Anchor,frame.RadiusM,sourceWorld.Recipe.Seed,Camp.SimulatedSeconds);
            foreach(var obj in objects)if(obj.Blueprint!=null&&!SurveyLivingShelter(obj,true))return;
            foreach(var obj in objects)
            {
                obj.WeatheredThroughCalendarDay=Math.Max(0,group.Situation.DepartureDay);
                if(obj.Blueprint!=null)
                {
                    while(NpcCampWork.NextPacking(obj.Blueprint,NpcCarryCampPoles(group),NpcTakeCampCover(group)) is CampComponent taken)NpcCampWork.Remove(obj,taken.Key);
                }
                if(obj.Kind==CampKind.Fire){obj.Burning=false;obj.EmberSeconds=0;obj.Materials.RemoveAll(CampRules.Fuel);obj.AshKg=.12*Math.Max(.15,1-group.TraceAge/60);}
                if(!Camp.Objects.Any(c=>c.Id==obj.Id))Camp.Objects.Add(obj);
            }
        }
        group.CampLoaded=true;
        StoreLivingCamp(group);var abandoned=LivingState.Camps.First(c=>c.Site==group.Situation.Camp.Id);abandoned.AbandonedCalendarDay=group.Situation.DepartureDay;
        AdvanceLivingTrace(group);
    }
    void StoreLivingCamp(LivingGroup group)
    {
        if(!group.CampLoaded)return;var state=LivingState;
        var memory=state.Camps.FirstOrDefault(c=>c.Site==group.Situation.Camp.Id);
        if(memory==null){memory=new HumanCampMemory{Site=group.Situation.Camp.Id,Group=group.Situation.Band.Id,Position=group.Anchor};state.Camps.Add(memory);}
        memory.LastSolarDay=PlayerRules.SolarDays;
        if(group.Situation.Band.People>600&&group.Situation.Camp.StreetLayout?.LocalTerrainAdmission==true){memory.HasCityFoundingOffset=true;memory.CityFoundingOffset=group.Situation.Camp.StreetLayout.CentreOffset;}
        // These are the same mutable local objects, not a historical snapshot.
        // Retain them when their render page unloads; copying every house and
        // material after each NPC contribution creates town-sized allocations.
        // Actual save/session copies and unobserved-work jobs detach explicitly.
        var visible=Camp.Objects.Where(c=>c.NpcSite==memory.Site&&c.NpcGroup==memory.Group);
        if(group.Situation.Band.People>600)
        {
            var current=visible.ToArray();var currentIds=current.Select(o=>o.Id).ToHashSet();
            memory.Objects.RemoveAll(o=>group.UrbanObjectIds.Contains(o.Id)||currentIds.Contains(o.Id));memory.Objects.AddRange(current);
            memory.ProjectedObjectIds=memory.ProjectedObjectIds.Concat(group.UrbanObjectIds).Distinct().ToList();
        }
        else memory.Objects=visible.ToList();
        // Actual visited camp state is retained, including player edits and
        // removed material. It cannot regenerate free goods when revisited.
        memory.Disturbed=true;
    }
    bool CreateLivingHuman(LivingGroup group,ForagerPersonSample person,HumanActivitySample activity,V point,HumanPersonMemory memory)
    {
        if(!ResolveLivingDryPoint(point,group.Grounded?group.Anchor:group.Situation.Camp.Position,out point))return false;
        TerrainHandoff.Coordinates(frame,point,out double x,out double z);
        double residentFloor=VisibleGround(x,z,double.NaN);if(double.IsNaN(residentFloor))return false;
        residentFloor=ExcavatedGround(x,z,residentFloor+SnowSupportOffset(x,z,residentFloor));
        if(memory?.Phenotype!=null){person.Phenotype=memory.Phenotype.Copy();person.Grooming=memory.Grooming?.Copy()??person.Grooming;}
        uint hash=HumanHash(person.Id);int variant=PlayerWorldEntry.Variant(person);
        int id=unchecked((int)(hash&0x3fffffffu))+100000;
        while(humanNpcs.Any(p=>p.Id==id))id++;
        var ageModel=Resources.Load<WorldGenHumanAgeLibrary>("HumanAges/Library")?.Find(humanLibrary.People[variant].Variant,person.AgeYears);
        var actor=CreateHuman(variant,id,true,ageModel,person);actor.ResidentId=person.Id;actor.GroupId=group.Situation.Band.Id;actor.Resident=person;actor.Routine=activity;if(AutomaticNpcPose(actor))actor.Graph.SetTimeUpdateMode(UnityEngine.Playables.DirectorUpdateMode.GameTime);
        actor.Root.name=person.Name+" · "+group.Situation.Band.Name;
        actor.Health=memory?.Health??100;actor.Bleeding=memory?.Bleeding?.Copy();
        if(actor.Bleeding!=null)
        {
            double elapsed=Math.Min(1e9,Math.Max(0,(PlayerRules.SolarDays-actor.Bleeding.LastUpdatedDays)*PlayerRules.Settings.RealMinutesPerDay*60));
            BleedingRules.Advance(actor.Bleeding,elapsed,.15);actor.Health=Math.Min(actor.Health,BleedingRules.HealthLimit(actor.Bleeding,100));
            if(actor.Health<=0){memory.Dead=true;memory.Health=0;DestroyHuman(actor);return false;}
        }
        actor.Motor=new TerrainMotion();actor.ResidentFloor=(px,pz)=>{
            double bare=VisibleGround(px,pz,double.NaN);
            return double.IsNaN(bare)?actor.Motor.Y-TerrainMotion.EyeHeightM:ExcavatedGround(px,pz,bare+SnowSupportOffset(px,pz,bare));
        };actor.Motor.SolidContact=(motor,oldX,oldY,oldZ)=>ResolveLivingSolidContact(actor,oldX,oldY,oldZ);actor.Motor.Place(x,z,residentFloor);actor.Planet=point;
        actor.Yaw=actor.TargetYaw=(float)(hash%360);actor.Root.transform.localPosition=new Vector3((float)(x-originX),(float)(actor.Motor.Y-TerrainMotion.EyeHeightM),(float)(z-originZ));
        actor.Root.transform.localRotation=Quaternion.Euler(0,actor.Yaw,0);
        if(ageModel!=null)
        {
            double heightFactor=person.AgeYears<ageModel.Years?1-(ageModel.Years-person.AgeYears)*.035:1+(person.AgeYears-ageModel.Years)*.018;
            actor.Root.transform.localScale=actor.PhenotypeScale*(float)(person.AgeYears<3?.58+.14*person.AgeYears:Math.Max(.78,Math.Min(1.09,heightFactor)));
        }
        actor.CurrentActivity=activity.Activity;InitializeNpcBelongings(actor,group);livingPeople.Add(person.Id,actor);humanNpcs.Add(actor);return true;
    }
    void UpdateLivingHuman(HumanActor actor,bool stopped,float dt)
    {
        UpdateLivingDetail(actor);
        if(actor.Health<=0){actor.Ragdoll?.SetPaused(stopped);return;}
        actor.SimulationAge+=dt;
        if(!livingGroups.TryGetValue(actor.GroupId,out var group)||actor.Routine==null)return;
        if(actor.Routine.Activity==HumanActivity.Carried){UpdateCarriedHuman(actor,dt);return;}
        bool automaticPose=deferNpcPoses&&AutomaticNpcPose(actor);
        long cost=profileLiving?System.Diagnostics.Stopwatch.GetTimestamp():0;
        bool tending=(group.Situation.Phase==HumanCampPhase.Occupied||group.Situation.Phase==HumanCampPhase.SettingUp)&&group.TenderDuty?.Person==actor.ResidentId&&Time.unscaledTimeAsDouble<group.TendUntil&&!NpcScheduledDuty(actor.Routine);
        var routine=tending?group.TenderDuty:actor.Routine;actor.CurrentActivity=routine.Activity;
        if(!stopped)UpdateNpcAwareness(actor);
        V target=tending?routine.Position:LivingPosition(group,routine.Position);
        bool mind=ApplyNpcPlan(actor,ref routine,ref target);
        bool safety=!stopped&&ApplyNpcSafety(actor,ref routine,ref target);mind|=safety;
        if(!tending&&!mind)target=LivingResourceTarget(actor,group,target);
        bool dailyTask=!stopped&&!mind&&PrepareNpcDailyTask(actor,group,routine,ref target);
        if(dailyTask&&actor.CurrentActivity!=routine.Activity)routine=new HumanActivitySample{Person=actor.ResidentId,Group=actor.GroupId,Activity=actor.CurrentActivity,Role=actor.CurrentActivity==HumanActivity.Watch?"SearchMissing":"Mourning",Position=target,Destination=target};
        bool campTask=!stopped&&!mind&&!dailyTask&&PrepareNpcCampTask(actor,group,ref routine,dt,ref target);
        bool materialTask=campTask||!mind&&!dailyTask&&PrepareNpcMaterialTask(actor,group,routine,dt,ref target);
        if(!stopped&&!mind&&!materialTask&&!dailyTask)PrepareNpcTaskGear(actor,group,routine,ref target);
        if(!mind&&!materialTask&&!dailyTask)AdvanceNpcMaterialUse(actor,group,routine,dt,target);
        if(!NpcWeirWadeAllowed(actor,target))target=LivingDryGoal(actor,target);
        string carryRole=NpcCarryRole(actor,group);
        TerrainHandoff.Coordinates(frame,target,out double tx,out double tz);
        var house=LivingHouse(actor);
        bool doorway=house!=null&&LivingDoorwayGoal(actor,house,ref tx,ref tz);actor.NavigationX=tx;actor.NavigationZ=tz;
        cost=LivingCost(0,cost);
        if(dt>0)
        {
            double dx=tx-actor.Motor.X,dz=tz-actor.Motor.Z,distance=Math.Sqrt(dx*dx+dz*dz);
            bool alarm=safety;
            {
                actor.TargetSpeed=distance>(doorway?.2:.35)?(float)Math.Min(actor.Resident.AgeYears<10?1:1.35,Math.Max(.12,distance*1.5)):0;
                if(mind&&routine.Activity==HumanActivity.Retreat&&distance>2)actor.TargetSpeed=personRunSpeed(actor.Resident);
                if(dailyTask&&routine.Activity==HumanActivity.Play&&routine.Role=="PlayChase"&&distance>1.5)actor.TargetSpeed=(float)routine.SpeedMps;
                if(safety&&actor.Threat.Response==NpcDangerResponse.Withdraw)actor.TargetSpeed=Math.Min(actor.TargetSpeed,1.6f);
                if(actor.TargetSpeed>0)actor.TargetYaw=(float)(Math.Atan2(dx,dz)*180/Math.PI);
                else if(routine.Activity==HumanActivity.Sleep&&house!=null)actor.TargetYaw=(float)house.Heading;
                else if(!mind&&(routine.Activity==HumanActivity.Socialise||routine.Activity==HumanActivity.Teach||routine.Activity==HumanActivity.Childcare))
                {TerrainHandoff.Coordinates(frame,group.Grounded?group.Anchor:group.Situation.Camp.Position,out double gx,out double gz);actor.TargetYaw=(float)(Math.Atan2(gx-actor.Motor.X,gz-actor.Motor.Z)*180/Math.PI);}
                // Slow down while turning, particularly near a precise work or
                // entrance target. Otherwise a walking-speed minimum makes a
                // small target unreachable because the actor circles around it.

            }
            // Unfamiliar visitors attract a look, not supernatural detection or
            // an immediate full-speed flight response. Aggression raises alarm.
            double playerRange=Math.Sqrt(Math.Pow(actor.Motor.X-motion.X,2)+Math.Pow(actor.Motor.Z-motion.Z,2));
            if(!alarm&&PlayerRules.Identity?.Group!=actor.GroupId&&playerRange<12&&playerRange>2&&actor.TargetSpeed<.1&&routine.Activity!=HumanActivity.Sleep&&LivingNoticesVisitor(actor,playerRange))
                actor.TargetYaw=(float)(Math.Atan2(motion.X-actor.Motor.X,motion.Z-actor.Motor.Z)*180/Math.PI);
            // Test the requested route before applying last frame's avoidance.
            // Looking along an old avoidance yaw can continually renew a turn
            // against an unrelated wall even while the doorway route is clear.
            bool refreshSupport=actor.SimulationAge>=actor.ObstacleAt,terrainAhead=false,solidAhead=false;
            if(refreshSupport)
            {
                bool moving=actor.Speed>.05f||actor.TargetSpeed>.05f;
                actor.ObstacleAt=actor.SimulationAge+(moving?.4:1.2);
                double fx=distance>.001?dx/distance:0,fz=distance>.001?dz/distance:0,probe=Math.Min(1.3,distance),headProbe=Math.Min(.65,distance);
                double px=actor.Motor.X+fx*probe,pz=actor.Motor.Z+fz*probe;
                float clearance=Math.Min(LivingHeadroom(actor),LivingHeadroom(actor,actor.Motor.X+fx*headProbe,actor.Motor.Z+fz*headProbe));
                float bodyHeight=(actor.AgeModel?.EyeHeight??actor.Definition.EyeHeight)*actor.Root.transform.localScale.y+.12f;
                actor.NpcCrawling=clearance<Math.Min(bodyHeight,1.22f);actor.NpcCrouching=clearance<bodyHeight;
                if(moving&&distance>.001)
                {
                    CacheLivingSolids(actor);bool scatterAhead=SteerLivingScatter(actor,tx,tz);
                    var next=walkingPatch.Sample(frame.Position(px,pz));double floor=ExcavatedGround(actor.Motor.X,actor.Motor.Z,VisibleGround(actor.Motor.X,actor.Motor.Z,actor.Motor.Y-TerrainMotion.EyeHeightM));
                    double nextFloor=ExcavatedGround(px,pz,VisibleGround(px,pz,double.NaN));
                    floor+=SnowSupportOffset(actor.Motor.X,actor.Motor.Z,floor);
                    if(!double.IsNaN(nextFloor))nextFloor+=SnowSupportOffset(px,pz,nextFloor);
                    terrainAhead=double.IsNaN(nextFloor)||next.Underwater&&!NpcWeirWadeAllowed(actor,frame.Position(px,pz))||nextFloor-floor>probe+.006||floor-nextFloor>.65;
                    LivingBodyCapsule(actor,actor.Motor.X,actor.Motor.Y,actor.Motor.Z,out var bottom,out var top,out float radius);
                    // A ramp-to-floor join is not one plane. Short support
                    // segments follow that real surface instead of cutting a
                    // long horizontal/chord cast through the ramp itself.
                    int segments=actor.Motor.Grounded?(int)Math.Ceiling(probe/.2):1;
                    var probeBottom=bottom;var probeTop=top;double previousFloor=floor;
                    for(int segment=1;segment<=segments&&!terrainAhead;segment++)
                    {
                        double span=probe/segments,sx=actor.Motor.X+fx*span*segment,sz=actor.Motor.Z+fz*span*segment;
                        double support=VisibleGround(sx,sz,double.NaN);
                        if(double.IsNaN(support)){terrainAhead=true;break;}
                        support=ExcavatedGround(sx,sz,support);support+=SnowSupportOffset(sx,sz,support);
                        if(support-previousFloor>span+.006){terrainAhead=true;break;}
                        var displacement=transform.TransformVector(new Vector3((float)(fx*span),actor.Motor.Grounded?(float)(support-previousFloor):0,(float)(fz*span)));
                        solidAhead=Physics.CapsuleCast(probeBottom,probeTop,radius,displacement.normalized,out var hit,displacement.magnitude,1<<ScatterSolidLayer,QueryTriggerInteraction.Ignore);
                        if(solidAhead){AvoidNpcSolid(actor,hit.collider,hit.normal);break;}
                        probeBottom+=displacement;probeTop+=displacement;previousFloor=support;
                    }
                    if(terrainAhead){actor.AvoidYaw=(float)(Math.Atan2(fx,fz)*180/Math.PI+65);actor.AvoidUntil=actor.SimulationAge+1.2;}
                    if(!terrainAhead&&!scatterAhead&&!solidAhead)actor.AvoidUntil=0;
                }
            }
            if(actor.SimulationAge<actor.AvoidUntil)actor.TargetYaw=actor.AvoidYaw;
            // Turning slowdown follows the chosen avoidance heading too; using
            // the blocked goal heading can stop all lateral escape movement.
            if(actor.TargetSpeed>0)actor.TargetSpeed*=Mathf.Clamp01((Mathf.Cos(Mathf.DeltaAngle(actor.Yaw,actor.TargetYaw)*Mathf.Deg2Rad)+.05f)/.6f);
            if(actor.SimulationAge>=actor.LoadAt){actor.LoadAt=actor.SimulationAge+.25;actor.CarriedKg=actor.Belongings?.CarriedMassKg??0;}
            actor.TargetSpeed*=(float)(1/(1+Math.Pow(Math.Max(0,actor.CarriedKg-8)/25,1.5)));
            ExertionRules.Advance(actor.Exertion,ExertionProfile.Human(),dt,Math.Pow(Math.Min(1,actor.TargetSpeed/6),1.35)*(1+actor.CarriedKg/30),CurrentWeather.TemperatureC);
            actor.TargetSpeed=Math.Min(actor.TargetSpeed,6*(float)actor.Exertion.PowerScale);
            actor.Yaw=Mathf.MoveTowardsAngle(actor.Yaw,actor.TargetYaw,dt*95);actor.Speed=Mathf.MoveTowards(actor.Speed,actor.TargetSpeed,dt*1.6f);
            if(terrainAhead)actor.Speed=0;else if(solidAhead)actor.Speed=Math.Min(actor.Speed,.25f);
            if(actor.NpcCrawling){actor.Speed=Math.Min(actor.Speed,.6f);actor.TargetSpeed=Math.Min(actor.TargetSpeed,.6f);}
            cost=LivingCost(1,cost);
            double beforeX=actor.Motor.X,beforeZ=actor.Motor.Z;
            bool walk=actor.Speed<1.7f,run=actor.Speed>4.2f;
            if(actor.Speed>.005f||!actor.Motor.Grounded||refreshSupport)actor.Motor.Move(dt,actor.Speed/(walk?TerrainMotion.WalkSpeedMps:run?TerrainMotion.RunSpeedMps:TerrainMotion.JogSpeedMps),0,0,actor.Yaw,0,run,false,
                actor.ResidentFloor,walk);
            ResolveLivingScatterContact(actor);
            float actual=(float)(Math.Sqrt(Math.Pow(actor.Motor.X-beforeX,2)+Math.Pow(actor.Motor.Z-beforeZ,2))/dt);
            cost=LivingCost(2,cost);
            float interval=LivingPoseInterval(actor);
            if(interval<=0||Time.unscaledTimeAsDouble>=actor.AnimationAt)
            {
                bool crouch=actor.NpcCrouching;
                float elapsed=(float)Math.Max(dt,actor.SimulationAge-actor.PoseAge);actor.PoseAge=actor.SimulationAge;actor.AnimationAt=NextLivingAnimation(actor.ResidentId,interval);AnimateHuman(actor,actual/(actor.Root.transform.localScale.y*actor.AgeMotionRatio),!actor.Motor.Grounded,crouch,elapsed);
                bool hearth=routine.Role=="HearthMeal"||routine.Role=="HearthSocial";
                string role=actual>.2f?(actor.NpcCrawling?"Crawl":null):hearth||actor.TaskWaiting?"SitGround":LivingWorkRole(routine.Activity);
                if(actual<.2f&&(routine.Role=="BriefNightWaking"||routine.Role=="PlayMakeBelieve"))role="SitGround";
                if(routine.Activity==HumanActivity.FetchWater&&group.Resources?.HasWater!=true)role="SitGround";
                if(crouch&&actual<=.2f&&role!="SleepSide")role="SitGround";
                actor.Shared?.Routine(role,(float)actor.SimulationAge+HumanHash(actor.ResidentId)%100,elapsed);
                string upperRole=hearth&&actual<=.2f&&routine.Activity==HumanActivity.Socialise?"Social":carryRole=="WaterCarry"?"ToolReady":carryRole;
                double strikeAge=actor.SimulationAge-actor.NpcAttackStarted;
                if(strikeAge>=0&&strikeAge<.7)upperRole=ItemUseRules.Profile(actor.Belongings?.QuickHeld).Primary==ItemPrimaryUse.Thrust?"SpearThrust1":"Punch";
                actor.Shared?.Carry(actor.NpcCrawling||actor.TargetSpeed>2.5f||carryRole=="FuelTend"?null:upperRole,strikeAge>=0&&strikeAge<.7?strikeAge:(float)actor.SimulationAge+HumanHash(actor.ResidentId)%100,elapsed);
                if(automaticPose){actor.DeferredPose=true;actor.DeferredCrouch=crouch&&role==null;}
                else{actor.Graph.Evaluate(0);if(crouch&&role==null)CorrectHumanCrouch(actor);ApplyHumanAgePose(actor);}
                string groundRole=role??(actual<.08f?"Idle":actual<2?"Walk":actual<4.5f?"Run":"Sprint");
                actor.PoseGroundLift=0;
                if(actor.AgeModel!=null)actor.PoseGroundLift=actor.AgeModel.Offset(groundRole);
                else if(actor.Shared!=null&&actor.Shared.Clips.TryGetValue(groundRole,out var groundClip))actor.PoseGroundLift=groundClip.GroundOffsetM;
            }
            cost=LivingCost(3,cost);
        }
        actor.Planet=frame.Position(actor.Motor.X,actor.Motor.Z);
        actor.Root.transform.localPosition=new Vector3((float)(actor.Motor.X-originX),(float)(actor.Motor.Y-TerrainMotion.EyeHeightM)+actor.PoseGroundLift*actor.Root.transform.localScale.y,(float)(actor.Motor.Z-originZ));actor.Root.transform.localRotation=Quaternion.Euler(0,actor.Yaw,0);
        if(!automaticPose)UpdateNpcProps(actor,group,actor.NpcCrawling||actor.TargetSpeed>2.5f?null:carryRole);
        LivingCost(4,cost);
    }
    static float personRunSpeed(ForagerPersonSample person)=>person.AgeYears<10?2.8f:person.AgeYears>65?3.2f:4.8f;
    static double NextLivingAnimation(long person,double interval)
    {
        double now=Time.unscaledTimeAsDouble;if(interval<=0)return now;
        double phase=(HumanHash(person)%1024)/1024d*interval;
        return (Math.Floor((now-phase)/interval)+1)*interval+phase;
    }
    void UpdateCarriedHuman(HumanActor actor,float dt)
    {
        actor.CurrentActivity=HumanActivity.Carried;
        var record=NpcPersonRecord(actor);long guardianId=record.Caregiver>0?record.Caregiver:actor.Routine.Partner;
        livingPeople.TryGetValue(guardianId,out var guardian);
        if(humanPlayer?.ResidentId==guardianId&&!DeathVisible)guardian=humanPlayer;
        if(guardian==null||guardian.Health<=0)
        {
            guardian=livingPeople.Values.Where(p=>p.GroupId==actor.GroupId&&p.Resident.AgeYears>=16&&p.Health>0&&HumanDistance(p.Planet,actor.Planet)<1.6&&NpcSees(p,actor.Root.transform.position+transform.up*.35f,3)).OrderBy(p=>HumanDistance(p.Planet,actor.Planet)).FirstOrDefault();
            if(guardian==null)
            {
                actor.Root.SetActive(true);if(actor.InfantCarrier!=null)actor.InfantCarrier.SetActive(false);actor.CurrentActivity=HumanActivity.Rest;actor.TaskDetail="without a nearby caregiver; waiting where last put down";
                TerrainHandoff.Coordinates(frame,actor.Planet,out double x,out double z);double floor=ExcavatedGround(x,z,VisibleGround(x,z,actor.Motor.Y-TerrainMotion.EyeHeightM));actor.Motor.Place(x,z,floor);
                actor.Root.transform.localPosition=new Vector3((float)(x-originX),(float)floor,(float)(z-originZ));actor.Shared?.Routine("SitGround",actor.SimulationAge,dt);actor.Graph.Evaluate(0);return;
            }
            record.Caregiver=guardian.ResidentId;
            NpcMemoryFor(guardian.ResidentId).Social.Record(new NpcIncident{Kind=NpcIncidentKind.Help,Subject=actor.ResidentId,SolarDay=PlayerRules.SolarDays,Position=actor.Planet,Detail="You reached "+actor.Resident.Name+" without a caregiver and took them into your care."});
        }
        actor.Root.SetActive(true);bool asleep=guardian==humanPlayer?campSleeping:guardian.Routine?.Activity==HumanActivity.Sleep&&guardian.Speed<.1f&&guardian.TargetSpeed<.1f;
        bool beside=asleep||guardian.Speed<.1f&&(guardian.Shared.ActionRole=="SitGround"||guardian.Shared.ActionRole=="WorkKneeling");
        if(guardian.Bones==null)guardian.Bones=guardian.Root.GetComponentsInChildren<Transform>(true).GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
        string role=asleep?"SleepSide":"SitGround";
        double range=frame==null?0:HumanDistance(guardian.Planet,Position);float interval=range<8?1f/30:range<50?1f/15:1f/8;
        if(dt>0&&(frame==null||Time.unscaledTimeAsDouble>=actor.AnimationAt||actor.Shared.ActionRole!=role))
        {float step=Math.Max(dt,interval);actor.AnimationAt=NextLivingAnimation(actor.ResidentId,interval);AnimateHuman(actor,0,false,false,step);actor.Shared?.Routine(role,Time.unscaledTime,step);actor.Graph.Evaluate(0);ApplyHumanAgePose(actor);}
        var yaw=Quaternion.Euler(0,guardian.Yaw,0);float lift=actor.AgeModel?.Offset(role)??0;
        var offset=new Vector3(.5f,lift*actor.Root.transform.localScale.y,0);
        if(beside)
        {
            float ground=(float)(guardian.Motor.Y-TerrainMotion.EyeHeightM);
            actor.Root.transform.localPosition=new Vector3(guardian.Root.transform.localPosition.x,ground+lift*actor.Root.transform.localScale.y,guardian.Root.transform.localPosition.z)+yaw*new Vector3(.55f,0,0);actor.Root.transform.localRotation=yaw;
        }
        else
        {
            if(actor.Bones==null)actor.Bones=actor.Root.GetComponentsInChildren<Transform>(true).GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
            var hip=actor.Root.transform.InverseTransformPoint(actor.Bones["pelvis"].position);
            var carry=NpcCarryOrientation(guardian);var seat=guardian.Bones["spine_02"].position+carry*new Vector3(0,.13f,-.15f);
            actor.Root.transform.rotation=carry;actor.Root.transform.position=seat-carry*Vector3.Scale(hip,actor.Root.transform.localScale);
        }
        actor.Planet=guardian.Planet;UpdateNpcInfantCarrier(actor,guardian,!beside);
        actor.Motor.Place(guardian.Motor.X,guardian.Motor.Z,guardian.Motor.Y-TerrainMotion.EyeHeightM);actor.Speed=0;
    }
    float LivingHeadroom(HumanActor actor)=>LivingHeadroom(actor,actor.Motor.X,actor.Motor.Z);
    float LivingHeadroom(HumanActor actor,double px,double pz)
    {
        float headroom=10;
        foreach(var obj in Camp.Objects)
        {
            if(obj.NpcGroup!=actor.GroupId||obj.Blueprint==null||HumanDistance(actor.Planet,obj.Position)>7)continue;
            var plan=obj.Blueprint;TerrainHandoff.Coordinates(frame,obj.Position,out double cx,out double cz);
            double dx=px-cx,dz=pz-cz,a=obj.Heading*Math.PI/180,x=dx*Math.Cos(a)-dz*Math.Sin(a),z=dx*Math.Sin(a)+dz*Math.Cos(a);
            if(PermanentDwellings.Design(plan.Design))
            {
                var entry=PermanentDwellings.Entrance(plan);double distance=Math.Sqrt(Math.Pow(x-entry.X,2)+Math.Pow(z-entry.Z,2));
                if(distance<.85)headroom=Math.Min(headroom,1.63f);
                else if(plan.Footprint.Contains(x,z))headroom=Math.Min(headroom,(float)(PermanentDwellings.Roof(plan,new V(x,0,z))-PermanentDwellings.Floor(plan)));
                continue;
            }
            if(Math.Abs(x)>plan.WidthM*.5||Math.Abs(z)>plan.DepthM*.5)continue;
            double height=CampBlueprints.Height(plan);
            if(plan.Design==CampDesign.RidgeTent)height*=1-Math.Abs(x)/(plan.WidthM*.5);
            else if(plan.Design==CampDesign.ConicalTent)height*=1-Math.Sqrt(x*x+z*z)/(plan.WidthM*.5);
            else if(plan.Design==CampDesign.BrushHut)height*=Math.Sqrt(Math.Max(0,1-(x*x+z*z)/(plan.WidthM*plan.WidthM*.25)));
            else if(plan.Design==CampDesign.LongHut)
            {double end=Math.Max(0,Math.Abs(z)-Math.Max(0,plan.DepthM-plan.WidthM)*.5);height*=Math.Sqrt(Math.Max(0,1-(x*x+end*end)/(plan.WidthM*plan.WidthM*.25)));}
            else if(plan.Design==CampDesign.LeanTo)height=.35+(height-.35)*(.5-z/plan.DepthM);
            else continue;
            // A roof can be high enough to stand under while its front flap is
            // lower. Anticipate that actual opening before the capsule hits it.
            if(z>plan.DepthM*.5-.8&&plan.Design!=CampDesign.LeanTo)
            {
                double opening=CampBlueprints.EntranceHeight(plan)-.05;
                if(Math.Abs(x)<.3&&(plan.Design==CampDesign.ConicalTent||plan.Design==CampDesign.BrushHut||plan.Design==CampDesign.LongHut))height=Math.Max(height,opening);
                height=Math.Min(height,opening);
            }
            headroom=Math.Min(headroom,(float)Math.Max(.35,height));
        }
        return headroom;
    }
    static string LivingWorkRole(HumanActivity activity)=>activity==HumanActivity.Sleep?"SleepSide":activity==HumanActivity.Rest||activity==HumanActivity.Childcare||activity==HumanActivity.Teach?"SitGround":activity==HumanActivity.Socialise?"Social":activity==HumanActivity.GatherPlants||activity==HumanActivity.GatherFuel||activity==HumanActivity.TendFire?"Gather":activity==HumanActivity.FetchWater?"Drink":activity==HumanActivity.PrepareFood?"Eat":activity==HumanActivity.Craft?"WorkKneeling":activity==HumanActivity.BuildCamp||activity==HumanActivity.RepairShelter?"WorkTwist":null;
    void CaptureLivingPerson(HumanActor actor)
    {
        if(actor.ResidentId==0)return;
        var memory=LivingState.People.FirstOrDefault(p=>p.Person==actor.ResidentId);
        if(memory==null){memory=new HumanPersonMemory{Person=actor.ResidentId,Group=actor.GroupId};LivingState.People.Add(memory);}
        bool justDied=actor.Health<=0&&!memory.Dead;
        memory.Health=actor.Health;memory.Dead=actor.Health<=0;memory.Position=actor.Planet;memory.SolarDays=PlayerRules.SolarDays;memory.Bleeding=actor.Bleeding?.Copy();
        memory.Inventory=actor.Belongings;
        memory.Phenotype??=actor.Resident?.Phenotype?.Copy();memory.Grooming??=actor.Resident?.Grooming?.Copy();
        if(justDied)ReportNotableDeath(memory,actor.Resident,actor.GroupId);
    }
    void ReportNotableDeath(HumanPersonMemory memory,ForagerPersonSample person,long group)
    {
        if(person!=null&&sourceWorld?.Prehistory?.Foragers is ForagerState regional)
        {
            var office=ForagerNotablePeople.AtBand(regional,group,LivingClock.Years);
            bool holdsOffice=office?.LocalPersonId==person.Id;
            var contributor=ForagerNotablePeople.ContributorAtBand(regional,group,LivingClock.Years,person.Id);
            if(holdsOffice||contributor!=null)
            {
                memory.OfficeholderDeath=new ForagerPersonRecord{Id=person.Id,Household=person.Household,Mother=person.Mother,Father=person.Father,Partner=person.Partner,Female=person.Female,BirthYear=person.BirthYear,DeathYear=person.DeathYear};
                // Calendar display/season offsets do not advance regional
                // history. Use its actual pending play clock for the event.
                memory.OfficeholderDeathSeconds=(long)Math.Floor(SimulationTime.Seconds(sourceWorld.Prehistory)+PlayerRules.PendingHistorySeconds);
                // Reuse the same saved/acknowledged consequential-person path.
                // A contributor without an office has no succession to invent.
                memory.OfficeholderPolity=holdsOffice?office.State:-1;memory.OfficeholderPolitySerial=holdsOffice?regional.Polities[office.State].Serial:0;memory.OfficeholderDeathApplied=false;
                OfficeholderDeathReported?.Invoke(memory);
            }
        }
    }
    void CaptureLivingHumans()
    {
        if(PlayerRules.Identity!=null)
        {
            var identity=PlayerRules.Identity;var memory=LivingState.People.FirstOrDefault(p=>p.Person==identity.Person.Id);
            if(memory==null){memory=new HumanPersonMemory{Person=identity.Person.Id,Group=identity.Group};LivingState.People.Add(memory);}
            bool justDied=Vitals.Dead&&!memory.Dead;
            memory.Position=Position;memory.Health=Vitals.Health;memory.Dead=Vitals.Dead;memory.SolarDays=PlayerRules.SolarDays;memory.Bleeding=Vitals.Bleeding?.Copy();
            memory.Phenotype??=identity.Person.Phenotype?.Copy();memory.Grooming??=identity.Person.Grooming?.Copy();
            if(justDied)ReportNotableDeath(memory,identity.Person,identity.Group);
        }
        foreach(var actor in livingPeople.Values)CaptureLivingPerson(actor);foreach(var group in livingGroups.Values)StoreLivingCamp(group);foreach(var trace in livingTraces.Values)StoreLivingCamp(trace);}
    void DisposeLivingHumans(){DisposeUrbanBuildings();DisposeUrbanClearings();DisposeCampClearing();npcInitialSupplyQueue.Clear();npcMaterialAdmission.Clear();npcCampGeometry.Clear();wildlifeHumanNeighbours.Clear();npcAwareness.Clear();livingGroups.Clear();livingPeople.Clear();livingTraces.Clear();livingOrdered=Array.Empty<LivingGroup>();}
    // Snapshot once when opening the map. Drawing each marker then needs only
    // a dictionary lookup, not a scan of visited camp memories every frame.
    public Dictionary<long,V> KnownSettlementPositions()
    {
        var positions=new Dictionary<long,V>();
        foreach(var camp in LivingState.Camps.Where(c=>c.AbandonedCalendarDay<0&&c.Position.Length>.5).OrderBy(c=>c.LastSolarDay))positions[camp.Group]=camp.Position;
        foreach(var group in livingGroups.Values.Where(g=>g.Situation.PermanentBase))
            if(group.CityRecommendedAnchor.HasValue||group.Grounded)positions[group.Situation.Band.Id]=group.CityRecommendedAnchor??group.Anchor;
        return positions;
    }
    PlayCommandResult ExecuteLivingCamps(string[] words)
    {
        var groups=livingGroups.Values.OrderBy(g=>g.Situation.DistanceToPlayerM).ToArray();
        if(words.Length==1)
        {
            var lines=new List<string>{LivingHumanDebug};
            for(int i=0;i<Math.Min(12,groups.Length);i++)
            {var g=groups[i].Situation;lines.Add((i+1)+". "+g.Band.Name+" · "+(g.DistanceToPlayerM/1000).ToString("F1")+" km · "+g.Band.People+" people · "+g.Phase);}
            lines.Add("/camps <number> for community details; /camps visit <number> to teleport for review.");return new PlayCommandResult(true,lines.ToArray());
        }
        bool visit=words.Length==3&&words[1].Equals("visit",StringComparison.OrdinalIgnoreCase);
        if(!int.TryParse(words[words.Length-1],out int index)||index<1||index>groups.Length)return new PlayCommandResult(false,"No such nearby community. /camps lists those within 50 km.");
        var group=groups[index-1];var band=group.Situation.Band;var f=sourceWorld.Prehistory.Foragers;
        if(visit)
        {
            if(band.People>600){BeginCityVisit(group);return new PlayCommandResult(true,"Locating the supported neighbourhood of "+band.Name+"...");}
            V destination=group.CityRecommendedAnchor??(group.Grounded?group.Anchor:group.Situation.Position);var east=V.Cross(new V(0,0,1),destination).Unit;
            destination=(destination+east*(25/frame.RadiusM)).Unit;Teleport(destination);motion.Y=Ground(0,0)+TerrainMotion.EyeHeightM;
            motion.VerticalSpeed=0;UpdateCamera();livingQueryAt=0;return new PlayCommandResult(true,"Visiting "+band.Name+".");
        }
        return new PlayCommandResult(true,band.Name,"Culture: "+f.Cultures[band.Culture].Name+" · language: "+f.Languages[band.Language].Name,
            "People: "+(group.Residents?.Members.Length??band.People)+" · "+band.Residence+" · "+group.Situation.Phase,
            "Camp: "+(group.Situation.Camp.ShelterAvailable?CampBlueprints.Name(group.Situation.Camp.Design)+" · "+group.Situation.Camp.Cover:"Open-air hearths and bedding")+" · "+Math.Max(0,group.Situation.DepartureDay-LivingClock.CalendarDay).ToString("F1")+" calendar days until departure.");
    }
}
