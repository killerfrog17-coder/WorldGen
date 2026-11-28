using System;
using System.Collections.Generic;
using System.Linq;

namespace WorldGen.Core
{
    public enum CompanionDogOrder { Stay,Follow }
    [Serializable] public sealed class CompanionDog
    {
        public ulong Id;public long Settlement,OwnerPerson;public int Ordinal,AppearanceSeed,Coat=-1;
        public bool Socialized,Dead;public double SizeScale=1,Trust=.3,Hunger=.35,Alertness,Heading,LastFedSolarDay=-1;
        public CompanionDogOrder Order;public V Position,Home,StayPosition;
        public bool Owned=>OwnerPerson>0;
        public string Mood=>Dead?"dead":Alertness>.4?"alert":Hunger>.75?"hungry":Trust<.65?"cautious":"content";
        public CompanionDog Copy()=>(CompanionDog)MemberwiseClone();
        public void Validate()
        {
            bool Unit(V p)=>double.IsFinite(p.X)&&double.IsFinite(p.Y)&&double.IsFinite(p.Z)&&Math.Abs(p.Length-1)<1e-5;
            bool Range(double v,double lo,double hi)=>double.IsFinite(v)&&v>=lo&&v<=hi;
            if(Id==0||Settlement<=0||OwnerPerson<0||Ordinal<0||Ordinal>2||Coat< -1||Coat>1000||!Socialized||
                !Range(SizeScale,.65,.95)||!Range(Trust,0,1)||!Range(Hunger,0,1)||!Range(Alertness,0,1)||!Range(Heading,-100000,100000)||
                !Range(LastFedSolarDay,-1,1e12)||!Unit(Position)||!Unit(Home)||!Unit(StayPosition)||!Enum.IsDefined(typeof(CompanionDogOrder),Order))throw new ArgumentException("Invalid companion dog.");
        }
    }
    // Only locally encountered/interacted dogs belong in a save. Regional history
    // stores no per-dog agents; untouched settlement dogs are deterministic queries.
    [Serializable] public sealed class CompanionDogState
    {
        public List<CompanionDog> Dogs=new List<CompanionDog>();
        public CompanionDogState Copy()=>new CompanionDogState{Dogs=Dogs.Select(d=>d.Copy()).ToList()};
        public void Validate()
        {if(Dogs==null)throw new ArgumentException("Missing companion dogs.");var ids=new HashSet<ulong>();foreach(var dog in Dogs){if(dog==null||!ids.Add(dog.Id))throw new ArgumentException("Duplicate or missing dog.");dog.Validate();}}
    }
    public static class CompanionDogs
    {
        public const double BefriendTrust=.65,FeedKg=.1,FeedIntervalSeconds=12;
        public static int SettlementCount(int seed,long settlement,int culture,int district,ForagerDevelopmentStage stage)
        {
            if(stage==ForagerDevelopmentStage.MiddlePaleolithic)return 0;
            double tradition=stage==ForagerDevelopmentStage.LatePaleolithic?.2:stage==ForagerDevelopmentStage.Epipaleolithic?.5:.75;
            if(Rng.Value(seed,"settlement-dog-tradition",unchecked(culture*7919+district*193))>=tradition||Rng.Value(seed,"settlement-dog-band",unchecked((int)settlement^(int)(settlement>>32)))>.85)return 0;
            return 1+(int)(Rng.Mix((uint)settlement^(uint)(settlement>>32)^(uint)seed)%3);
        }
        public static CompanionDog SettlementDog(int seed,long settlement,int ordinal,V home)
        {
            if(settlement<=0||ordinal<0||ordinal>2)throw new ArgumentException("Invalid settlement dog identity.");
            uint a=Rng.Mix((uint)settlement^(uint)seed^(uint)(ordinal+1)*7919u),b=Rng.Mix((uint)(settlement>>32)^a^0x71d09b35u);
            // Separate from regional wildlife IDs (low 61 bits) and manual spawns (faf0...).
            ulong id=0xd090000000000000UL|(((ulong)b<<32|a)&0x000fffffffffffffUL);
            var dog=new CompanionDog{Id=id,Settlement=settlement,Ordinal=ordinal,Socialized=true,AppearanceSeed=unchecked((int)a),SizeScale=.7+(b%220)*.001,
                Trust=.28+(a%140)*.001,Position=home,Home=home,StayPosition=home};dog.Validate();return dog;
        }
        public static bool Food(Possession food)=>food!=null&&(food.Kind==PossessionKind.RawMeat||food.Kind==PossessionKind.RawFish||food.Kind==PossessionKind.AnimalFat)&&food.MassKg>0&&!food.Burnt&&food.FoodToxicity<=.05;
        public static bool Feed(CompanionDog dog,Possession food,double solarDay,double realSecondsPerSolarDay,out double consumedKg,out string reason)
        {
            consumedKg=0;reason="";
            if(dog==null||dog.Dead||!dog.Socialized){reason="Only a socialized settlement dog accepts hand feeding.";return false;}
            if(!Food(food)){reason="Offer unspoiled meat, fish or animal fat from your belongings.";return false;}
            if(!double.IsFinite(solarDay)||solarDay<0||!double.IsFinite(realSecondsPerSolarDay)||realSecondsPerSolarDay<=0){reason="Dog feeding clock is unavailable.";return false;}
            if(dog.LastFedSolarDay>=0&&(solarDay-dog.LastFedSolarDay)*realSecondsPerSolarDay<FeedIntervalSeconds){reason="Give the dog a moment to finish eating.";return false;}
            if(dog.Hunger<.02){reason="The dog is full.";return false;}
            consumedKg=Math.Min(FeedKg,food.MassKg);food.MassKg-=consumedKg;
            dog.Hunger=Math.Max(0,dog.Hunger-consumedKg*1.2);dog.Trust=Math.Min(1,dog.Trust+consumedKg*1.9);dog.LastFedSolarDay=solarDay;
            return true;
        }
        public static bool Befriend(CompanionDog dog,long player,out string reason)
        {
            reason="";
            if(dog==null||dog.Dead||!dog.Socialized){reason="Wild wolves cannot become companions through this interaction.";return false;}
            if(player<=0||dog.Owned){reason="This dog already has a companion.";return false;}
            if(dog.Trust<BefriendTrust){reason="The dog is still cautious. Offer food and give it time.";return false;}
            dog.OwnerPerson=player;dog.Order=CompanionDogOrder.Follow;dog.StayPosition=dog.Position;return true;
        }
        public static bool Command(CompanionDog dog,long player,CompanionDogOrder order)
        {if(dog==null||dog.Dead||!dog.Owned||dog.OwnerPerson!=player||!Enum.IsDefined(typeof(CompanionDogOrder),order))return false;dog.Order=order;if(order==CompanionDogOrder.Stay)dog.StayPosition=dog.Position;return true;}
        public static void Advance(CompanionDog dog,double seconds)
        {if(dog==null||dog.Dead||!double.IsFinite(seconds)||seconds<=0)return;dog.Hunger=Math.Min(1,dog.Hunger+seconds/7200);dog.Alertness=Math.Max(0,dog.Alertness-seconds/8);}
    }
}
