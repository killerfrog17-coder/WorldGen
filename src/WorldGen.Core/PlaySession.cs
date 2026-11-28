using System;
using System.Linq;

namespace WorldGen.Core
{
    /// <summary>Save/game rules, deliberately separate from the immutable generation recipe.</summary>
    [Serializable]
    public sealed class PlaySettings
    {
        public double HorizontalScale=.1,RealMinutesPerDay=60,CalendarDaysPerDay=1,StructureDensity=1;
        [System.Runtime.Serialization.OptionalField] public double ItemCraftingTimeMultiplier=1;
        [System.Runtime.Serialization.OptionalField] public CelestialSettings Sky=new CelestialSettings();
        [System.Runtime.Serialization.OptionalField] public double MoonVisualExaggeration=3,SunVisualExaggeration=3;
        [System.Runtime.Serialization.OnDeserializing] void InitializeOptionalSky(System.Runtime.Serialization.StreamingContext context){Sky=null;MoonVisualExaggeration=SunVisualExaggeration=1;ItemCraftingTimeMultiplier=1;}
        public PlaySettings Copy(){var s=(PlaySettings)MemberwiseClone();s.Sky=Sky?.Copy();return s;}
        public void Validate()
        {
            void Range(double v,double low,double high,string name){if(double.IsNaN(v)||double.IsInfinity(v)||v<low||v>high)throw new ArgumentException("Invalid "+name+".");}
            Range(HorizontalScale,.01,2,"horizontal scale");Range(RealMinutesPerDay,1,10080,"day length");
            Range(CalendarDaysPerDay,1,365,"calendar compression");Range(StructureDensity,0,100,"structure density");
            Range(ItemCraftingTimeMultiplier,.1,20,"item crafting time multiplier");
            Range(MoonVisualExaggeration,.01,20,"moon visual exaggeration");Range(SunVisualExaggeration,.01,20,"sun visual exaggeration");
            Sky?.Validate();
        }
    }
    [Serializable]
    public sealed class PlaySession
    {
        public string Version="play-session-1";
        public PlaySettings Settings=new PlaySettings();
        public double SolarDays,PendingHistorySeconds;
        [System.Runtime.Serialization.OptionalField] public double CalendarOffsetSeconds;
        [System.Runtime.Serialization.OptionalField] public int MeridianVersion;
        [System.Runtime.Serialization.OptionalField] public double PrimeMeridianLongitude;
        public bool HasPlayer,Flying;
        [System.Runtime.Serialization.OptionalField] public string WatercraftId="";
        [System.Runtime.Serialization.OptionalField] public int PlayerHumanVariant=-1;
        [System.Runtime.Serialization.OptionalField] public PlayerIdentity Identity;
        [System.Runtime.Serialization.OptionalField] public double CameraDistance;
        [System.Runtime.Serialization.OptionalField] public bool CameraDistanceLocked;
        [System.Runtime.Serialization.OptionalField] public int HumanRunStyle;
        [System.Runtime.Serialization.OptionalField] public GameMode Mode=GameMode.Creative;
        [System.Runtime.Serialization.OptionalField] public PlayerSurvival Survival=new PlayerSurvival();
        [System.Runtime.Serialization.OptionalField] public PlayerInventory Inventory=new PlayerInventory();
        [System.Runtime.Serialization.OnDeserializing] void InitializeOptionalHuman(System.Runtime.Serialization.StreamingContext context){PlayerHumanVariant=-1;Mode=GameMode.Creative;Survival=new PlayerSurvival();}
        public V PlayerPosition;
        public double Heading,Pitch,HeightAboveGround=1.65;
        public ulong CaveSystemId;
        public V CaveEntrancePosition;
        // Absolute radial eye elevation, independent of the tangent render frame.
        public double CaveEyeElevationM;
        [System.Runtime.Serialization.OptionalField] public WildlifeState Wildlife=new WildlifeState();
        [System.Runtime.Serialization.OptionalField] public CampState Camp=new CampState();
        [System.Runtime.Serialization.OptionalField] public HumanLocalState Humans=new HumanLocalState();
        [System.Runtime.Serialization.OptionalField] public CompanionDogState Dogs=new CompanionDogState();
        public ManagedLivestockState Livestock=new ManagedLivestockState();
        public PlaySession Copy(){var s=(PlaySession)MemberwiseClone();s.Settings=Settings.Copy();s.Survival=Survival?.Copy()??new PlayerSurvival();s.Inventory=Inventory?.Copy()??new PlayerInventory();s.Wildlife=Wildlife?.Copy()??new WildlifeState();s.Camp=Camp?.Copy()??new CampState();s.Humans=Humans?.Copy()??new HumanLocalState();s.Dogs=Dogs?.Copy()??new CompanionDogState();s.Livestock=Livestock?.Copy()??new ManagedLivestockState();s.Identity=Identity?.Copy();return s;}
        public static PlaySession Legacy()=>new PlaySession{Settings=new PlaySettings{HorizontalScale=1,Sky=CelestialSettings.Preset("No moons"),MoonVisualExaggeration=1,SunVisualExaggeration=1}};
        public void Validate()
        {
            if(!Enum.IsDefined(typeof(GameMode),Mode))throw new ArgumentException("Invalid game mode.");
            Identity?.Validate();
            Survival=Survival??new PlayerSurvival();Survival.Validate();
            Inventory=Inventory??new PlayerInventory();
            if(Identity!=null&&string.Equals(Inventory.PlayerName,Identity.Person.Name,StringComparison.OrdinalIgnoreCase))Inventory.PlayerName=Identity.Person.Name;
            Inventory.Validate();Wildlife=Wildlife??new WildlifeState();Wildlife.Validate();
            Camp=Camp??new CampState();Camp.Validate();Humans=Humans??new HumanLocalState();Humans.Validate();
            Dogs=Dogs??new CompanionDogState();Dogs.Validate();
            Livestock=Livestock??new ManagedLivestockState();Livestock.Validate();
            CampBlueprints.ValidateContents(Camp,Inventory);
            if(!string.IsNullOrEmpty(WatercraftId)&&!Camp.Objects.Any(c=>c.Id==WatercraftId&&PrimitiveWatercraft.Boat(c)))throw new ArgumentException("Missing boarded watercraft.");
            var carriedIds=new System.Collections.Generic.HashSet<string>(Inventory.Items.ConvertAll(p=>p.Id));
            foreach(var c in Camp.Objects)foreach(var p in c.OwnedMaterials())if(carriedIds.Contains(p.Id))throw new ArgumentException("A placed material cannot also be in the inventory.");
            if(PlayerHumanVariant< -1||PlayerHumanVariant>5||HumanRunStyle<0||HumanRunStyle>3||!Finite(CameraDistance)||CameraDistance<0||CameraDistance>12)throw new ArgumentException("Invalid human or camera state.");
            if(Version!="play-session-1"||Settings==null)throw new ArgumentException("Unsupported play session.");Settings.Validate();
            bool Finite(double v)=>!double.IsNaN(v)&&!double.IsInfinity(v);
            if(!Finite(CaveEyeElevationM)||Math.Abs(CaveEyeElevationM)>1e7||CaveSystemId!=0&&(!HasPlayer||!Finite(CaveEntrancePosition.Length)||Math.Abs(CaveEntrancePosition.Length-1)>1e-5))throw new ArgumentException("Invalid cave player location.");
            if(MeridianVersion<0||MeridianVersion>1||!Finite(PrimeMeridianLongitude)||PrimeMeridianLongitude< -180||PrimeMeridianLongitude>=180||!Finite(SolarDays)||SolarDays<0||!Finite(CalendarOffsetSeconds)||Math.Abs(CalendarOffsetSeconds)>1e15||!Finite(PendingHistorySeconds)||PendingHistorySeconds<0||PendingHistorySeconds>1e12||
                !Finite(Heading)||!Finite(Pitch)||Math.Abs(Pitch)>85||!Finite(HeightAboveGround)||(Mode==GameMode.Spectator?HeightAboveGround< -1e7:HeightAboveGround<0)||HeightAboveGround>1e7||
                HasPlayer&&(!Finite(PlayerPosition.X)||!Finite(PlayerPosition.Y)||!Finite(PlayerPosition.Z)||Math.Abs(PlayerPosition.Length-1)>1e-5))throw new ArgumentException("Invalid play session state.");
        }
        // Visual solar cycles and historical/seasonal time have intentionally independent rates.
        // Fractional seconds survive saves; committed historical time remains in the existing event calendar.
        public void Accumulate(double realSeconds)
        {
            if(double.IsNaN(realSeconds)||double.IsInfinity(realSeconds)||realSeconds<0)throw new ArgumentOutOfRangeException(nameof(realSeconds));
            double days=realSeconds/(Settings.RealMinutesPerDay*60);SolarDays+=days;PendingHistorySeconds+=days*86400*Settings.CalendarDaysPerDay;
        }
        public void Consume(double seconds)=>PendingHistorySeconds=Math.Max(0,PendingHistorySeconds-seconds);
        public double SolarHour=>((SolarDays+.375)%1)*24; // Reference time at the saved prime meridian; initially09:00.
        public double OfficialLongitude(double longitude)=>WrapDegrees(longitude-PrimeMeridianLongitude);
        public double LocalSolarHour(double longitude)=>WrapHours(SolarHour+OfficialLongitude(longitude)/15);
        public void SetLocalSolarHour(double hour,double longitude)
        {double reference=WrapHours(hour-OfficialLongitude(longitude)/15);SolarDays=Math.Floor(SolarDays)+((reference/24-.375+1)%1);}
        static double WrapDegrees(double angle)=>angle-360*Math.Floor((angle+180)/360);
        static double WrapHours(double hour){double value=hour-24*Math.Floor(hour/24);return value<1e-10||value>24-1e-10?0:value;}
        public double StructureCountFactor=>Settings.HorizontalScale*Settings.HorizontalScale*Settings.StructureDensity;
    }
}
