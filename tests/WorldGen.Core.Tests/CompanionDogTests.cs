using WorldGen.Core;
using WorldGen.Serialization;

static class CompanionDogTests
{
    public static void Run()
    {
        int n=0;void Check(bool ok,string message){if(!ok)throw new Exception(message);n++;}
        var home=new V(1,0,0);var dog=CompanionDogs.SettlementDog(17,9123,0,home);var same=CompanionDogs.SettlementDog(17,9123,0,home);
        Check(dog.Id==same.Id&&dog.AppearanceSeed==same.AppearanceSeed&&dog.SizeScale==same.SizeScale,"Settlement dogs regenerate deterministically");
        Check(dog.Id!=CompanionDogs.SettlementDog(17,9123,1,home).Id,"Settlement dogs have separate identities");
        Check(!dog.Owned&&!CompanionDogs.Befriend(dog,7,out _),"Socialized dogs still require earned trust");
        var wild=dog.Copy();wild.Socialized=false;wild.Trust=1;
        var meat=new Possession{Kind=PossessionKind.RawMeat,MassKg=1};
        Check(!CompanionDogs.Feed(wild,meat,0,3600,out _,out _)&&!CompanionDogs.Befriend(wild,7,out _),"Feeding does not instantly tame wild wolves");
        var poison=new Possession{Kind=PossessionKind.RawFish,MassKg=1,FoodToxicity=.8};
        Check(!CompanionDogs.Feed(dog,poison,0,3600,out _,out _)&&poison.MassKg==1,"Unsafe food is rejected without loss");
        double before=meat.MassKg;Check(CompanionDogs.Feed(dog,meat,0,3600,out double used,out _),"Socialized dog accepts actual food");
        Check(Math.Abs(before-meat.MassKg-used)<1e-9&&Math.Abs(used-.1)<1e-9,"Feeding consumes only a real portion");
        double trust=dog.Trust;Check(!CompanionDogs.Feed(dog,meat,0,3600,out _,out _)&&dog.Trust==trust,"Repeated input cannot skip eating time");
        CompanionDogs.Advance(dog,12);Check(CompanionDogs.Feed(dog,meat,12d/3600,3600,out _,out _),"Another portion is accepted after eating");
        CompanionDogs.Advance(dog,12);Check(CompanionDogs.Feed(dog,meat,24d/3600,3600,out _,out _),"A cautious dog can earn enough trust");
        Check(CompanionDogs.Befriend(dog,7,out _)&&dog.OwnerPerson==7&&dog.Order==CompanionDogOrder.Follow,"Befriending assigns persistent ownership and follow");
        Check(!CompanionDogs.Command(dog,8,CompanionDogOrder.Stay),"Another person cannot command a companion");
        dog.Position=new V(0,1,0);Check(CompanionDogs.Command(dog,7,CompanionDogOrder.Stay)&&dog.StayPosition.Y==1,"Stay remembers the actual ordered position");
        dog.Alertness=1;Check(dog.Mood=="alert","Nearby danger has an observable mood");
        var play=new PlaySession{Dogs=new CompanionDogState{Dogs=new(){dog}}};var saved=WorldJson.Read<PlaySession>(WorldJson.Write(play));saved.Validate();
        var restored=saved.Dogs.Dogs.Single();Check(restored.OwnerPerson==7&&restored.Order==CompanionDogOrder.Stay&&restored.Position.Y==1&&restored.Alertness==1,"Save/load retains ownership, order, position and mood");
        var copy=saved.Copy();copy.Dogs.Dogs[0].Trust=0;Check(saved.Dogs.Dogs[0].Trust>0,"Player save copies dog state deeply");
        var duplicate=new CompanionDogState{Dogs=new(){dog,dog.Copy()}};bool rejected=false;try{duplicate.Validate();}catch(ArgumentException){rejected=true;}Check(rejected,"Duplicate saved dog identities rejected");
        bool empty=false,present=false;for(int culture=0;culture<30;culture++)for(int band=1;band<12;band++)
        {
            Check(CompanionDogs.SettlementCount(17,band,culture,2,ForagerDevelopmentStage.MiddlePaleolithic)==0,"Middle Paleolithic groups do not automatically have dogs");
            int count=CompanionDogs.SettlementCount(17,band,culture,2,ForagerDevelopmentStage.Mesolithic);empty|=count==0;present|=count>0;
            Check(count>=0&&count<=3,"Local dog counts remain bounded");
        }
        Check(empty&&present,"Later settlement traditions retain dog-free communities as well as dogs");
        dog.Dead=true;Check(!CompanionDogs.Command(dog,7,CompanionDogOrder.Follow),"Dead companions do not follow");
        Console.WriteLine("PASS "+n+" companion dog settlement, food, trust, orders and save checks");
    }
}
