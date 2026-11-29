using System;
using System.Collections.Generic;
using System.Runtime.Serialization;

namespace WorldGen.Core
{
    public enum TrackFootShape { None,Paw,SplitHoof,SolidHoof,Bird,HoppingFoot,RoundPad,HumanFoot }
    public enum TrackSubstrate { Mud,Soil,Sand,Snow,Organic,Gravel,Rock,SaltCrust }

    [Serializable] public sealed class TrackSign
    {
        public ulong Id,SourceId,GroupId,CaveSystemId;
        public string Species="";
        public V Position,Direction;
        public double SizeM,Strength,CreatedDays,WeatherDays,CaveFloorElevationM;
        public TrackFootShape FootShape;
        public TrackSubstrate Substrate;
        public TrackSign Copy()=>(TrackSign)MemberwiseClone();
        public void Validate()
        {
            if(Id==0||SourceId==0&&GroupId==0||!HuntingEvidence.SpeciesValid(Species)||!HuntingEvidence.Unit(Position)||!HuntingEvidence.Tangent(Position,Direction)||
                !ItemUseRules.Finite(SizeM)||SizeM<=0||SizeM>1||!ItemUseRules.Finite(Strength)||Strength<=0||Strength>1||
                !ItemUseRules.Finite(CreatedDays)||CreatedDays<0||!ItemUseRules.Finite(WeatherDays)||!ItemUseRules.Finite(CaveFloorElevationM)||
                !Enum.IsDefined(typeof(TrackFootShape),FootShape)||FootShape==TrackFootShape.None||!Enum.IsDefined(typeof(TrackSubstrate),Substrate))throw new ArgumentException("Invalid wildlife track sign.");
        }
    }
    /// <summary>One accepted local group move, never a route inferred from a goal.
    /// Private setters preserve immutable endpoints/clocks during normal play.</summary>
    [DataContract] public sealed class WildlifePassage
    {
        [DataMember] public ulong Sequence {get;private set;}
        [DataMember] public V Start {get;private set;}
        [DataMember] public V End {get;private set;}
        [DataMember] public double StartDays {get;private set;}
        [DataMember] public double EndDays {get;private set;}
        [DataMember] public double StartWeatherDays {get;private set;}
        [DataMember] public double EndWeatherDays {get;private set;}
        public WildlifePassage(ulong sequence,V start,V end,double startDays,double endDays,double startWeatherDays,double endWeatherDays)
        {Sequence=sequence;Start=start;End=end;StartDays=startDays;EndDays=endDays;StartWeatherDays=startWeatherDays;EndWeatherDays=endWeatherDays;Validate();}
        public WildlifePassage Copy()=>new WildlifePassage(Sequence,Start,End,StartDays,EndDays,StartWeatherDays,EndWeatherDays);
        public void Validate()
        {
            if(Sequence==0||!HuntingEvidence.Unit(Start)||!HuntingEvidence.Unit(End)||(End-Start).Length<1e-10||
                !ItemUseRules.Finite(StartDays)||StartDays<0||!ItemUseRules.Finite(EndDays)||EndDays<=StartDays||
                !ItemUseRules.Finite(StartWeatherDays)||!ItemUseRules.Finite(EndWeatherDays)||EndWeatherDays<StartWeatherDays)throw new ArgumentException("Invalid accepted wildlife passage.");
        }
    }
    public static class HuntingEvidence
    {
        public const int TrackCapacity=4096,BloodCapacity=4096,PassageCapacity=16;
        public const double MaximumTrackAgeDays=7,MaximumBloodAgeDays=3,MaximumPassageM=256;
        public static bool Unit(V p)=>ItemUseRules.Finite(p.Length)&&Math.Abs(p.Length-1)<1e-5;
        public static bool Tangent(V position,V direction)=>Unit(direction)&&Math.Abs(V.Dot(position,direction))<1e-4;
        // V's deterministic scalar rounding is intended for metre-scale math.
        // Normalize physical displacements, not centimetres divided by a planet.
        public static V TravelDirection(V at,V from,V to,double radiusM)=>V.Tangent(at,(to-from)*radiusM);
        public static bool SpeciesValid(string species)
        {
            if(string.IsNullOrEmpty(species)||species.Length>80)return false;
            foreach(char c in species)if(!char.IsLetterOrDigit(c)&&c!='-'&&c!='_')return false;
            return true;
        }
        public static TrackFootShape ClassifyFoot(string species)
        {
            string s=(species??"").ToLowerInvariant();
            bool Has(params string[] words){foreach(string word in words)if(s.Contains(word))return true;return false;}
            if(Has("sea-lion","seal","walrus","dolphin","whale","orca","shark","snake","python","viper","cobra","catfish","flying-fox")||s=="bat"||s.StartsWith("bat-")||s.EndsWith("-bat"))return TrackFootShape.None;
            if(Has("mongoose"))return TrackFootShape.Paw;
            if(Has("elephant","mammoth","mastodon","hippo","rhinoceros"))return TrackFootShape.RoundPad;
            if(Has("kangaroo","wallaby","hare","rabbit","jerboa"))return TrackFootShape.HoppingFoot;
            if(Has("zebra","horse","donkey","ass-","tapir"))return TrackFootShape.SolidHoof;
            if(Has("deer","moose","elk","reindeer","antelope","gazelle","wildebeest","buffalo","bison","cattle","sheep","goat","ibex","mouflon","musk-ox","boar","pig","warthog","giraffe","okapi","camel","guanaco","llama"))return TrackFootShape.SplitHoof;
            if(Has("bird","eagle","hawk","owl","vulture","falcon","ostrich","emu","cassowary","chicken","grouse","pheasant","quail","turkey","peacock","duck","goose","swan","flamingo","pelican","crane","stork","heron","ibis","tern","gull","penguin","parrot","crow","raven","woodpecker","pigeon","dove","kingfisher","kiwi","puffin","roadrunner","sandpiper"))return TrackFootShape.Bird;
            if(Has("wolf","dog","fox","dhole","hyena","lion","tiger","leopard","cheetah","jaguar","puma","lynx","caracal","cat","bear","badger","otter","marten","weasel","wolverine","raccoon","mongoose","meerkat","civet","genet","ferret","rat","mouse","vole","lemming","squirrel","beaver","porcupine","hedgehog","monkey","baboon","ape","chimp","gorilla","mandrill","lemur","panda","wombat","koala"))return TrackFootShape.Paw;
            return TrackFootShape.None;
        }
        public static TrackSubstrate SubstrateAt(GroundSurface ground,double snowWaterMm,double soilWetness)
        {
            if(snowWaterMm>=1)return TrackSubstrate.Snow;
            switch(ground.Material)
            {
                case GroundMaterial.Sand:return TrackSubstrate.Sand;
                case GroundMaterial.Gravel:return TrackSubstrate.Gravel;
                case GroundMaterial.Salt:return soilWetness>=.55?TrackSubstrate.Mud:TrackSubstrate.SaltCrust;
                case GroundMaterial.Rock:case GroundMaterial.Ice:return TrackSubstrate.Rock;
                case GroundMaterial.Organic:return TrackSubstrate.Organic;
                default:return soilWetness>=.55?TrackSubstrate.Mud:TrackSubstrate.Soil;
            }
        }
        public static double InitialStrength(TrackSubstrate substrate,double wetness,bool grounded=true,bool swimming=false,bool flying=false)
        {
            if(!grounded||swimming||flying||!ItemUseRules.Finite(wetness))return 0;
            switch(substrate)
            {
                case TrackSubstrate.Mud:return .95-.2*D.Clamp((wetness-.8)/.2);
                case TrackSubstrate.Snow:return 1;
                case TrackSubstrate.Sand:return .85;
                case TrackSubstrate.Soil:return .35+.3*D.Clamp(wetness);
                case TrackSubstrate.Organic:return .25;
                case TrackSubstrate.Gravel:return .06;
                case TrackSubstrate.SaltCrust:return .28+.35*D.Clamp(wetness);
                default:return 0;
            }
        }
        public static bool RecordPassage(WildlifeGroup group,V from,V to,double startDays,double endDays,double startWeatherDays,double endWeatherDays,double radiusM,bool acceptedGroundMove=true)
        {
            if(group==null||!acceptedGroundMove||!Unit(from)||!Unit(to)||!ItemUseRules.Finite(radiusM)||radiusM<=0)return false;
            double distance=(to-from).Length*radiusM;
            if(distance<.1||distance>MaximumPassageM||!ItemUseRules.Finite(startDays)||startDays<0||!ItemUseRules.Finite(endDays)||endDays<=startDays||
                !ItemUseRules.Finite(startWeatherDays)||!ItemUseRules.Finite(endWeatherDays)||endWeatherDays<startWeatherDays)return false;
            group.Passages=group.Passages??new List<WildlifePassage>();
            if(group.Passages.Count>0&&startDays<group.Passages[group.Passages.Count-1].EndDays)return false;
            if(group.PassageSequence==ulong.MaxValue)throw new InvalidOperationException("Wildlife passage sequence exhausted.");
            var segment=new WildlifePassage(++group.PassageSequence,from,to,startDays,endDays,startWeatherDays,endWeatherDays);
            while(group.Passages.Count>=PassageCapacity)group.Passages.RemoveAt(0);
            group.Passages.Add(segment);return true;
        }
        public static ulong SampleId(ulong groupId,ulong sequence,int ordinal)
        {
            if(groupId==0||sequence==0||ordinal<0)throw new ArgumentException("Invalid passage sample identity.");
            uint low=Rng.Mix(unchecked((uint)groupId^(uint)(sequence>>32)^(uint)ordinal*0x9e3779b9u));
            uint high=Rng.Mix(unchecked((uint)(groupId>>32)^(uint)sequence^low^0xa57c31e9u));
            ulong id=((ulong)high<<32)|low;return id==0?1:id;
        }
        public static ulong NextTrackId(WildlifeState state,ulong sourceId)
        {
            if(state==null||sourceId==0)throw new ArgumentException("A saved wildlife state and real track source are required.");
            if(state.TrackSequence==ulong.MaxValue)throw new InvalidOperationException("Wildlife track sequence exhausted.");
            return SampleId(sourceId,++state.TrackSequence,0);
        }
        public static bool TrySamplePassage(WildlifeGroup group,WildlifePassage segment,int ordinal,double spacingM,double radiusM,TrackSubstrate substrate,double strength,double sizeM,out TrackSign sign,TrackFootShape? footShape=null)
        {
            sign=null;
            if(group==null||segment==null||ordinal<0||!ItemUseRules.Finite(spacingM)||spacingM<.1||!ItemUseRules.Finite(radiusM)||radiusM<=0||strength<=0)return false;
            double length=(segment.End-segment.Start).Length*radiusM,distance=(ordinal+.5)*spacingM;
            TrackFootShape shape=footShape??ClassifyFoot(group.Species);
            if(length>MaximumPassageM||distance>=length||shape==TrackFootShape.None)return false;
            double t=distance/length;V at=(segment.Start*(1-t)+segment.End*t).Unit;
            sign=new TrackSign{Id=SampleId(group.Id,segment.Sequence,ordinal),GroupId=group.Id,Species=group.Species,Position=at,Direction=TravelDirection(at,segment.Start,segment.End,radiusM),
                SizeM=sizeM,Strength=strength,FootShape=shape,Substrate=substrate,CreatedDays=segment.StartDays+(segment.EndDays-segment.StartDays)*t,
                WeatherDays=segment.StartWeatherDays+(segment.EndWeatherDays-segment.StartWeatherDays)*t};
            sign.Validate();return true;
        }
        public static bool AddTrack(WildlifeState state,TrackSign sign)
        {
            if(state==null||sign==null)throw new ArgumentNullException();sign.Validate();
            state.Tracks=state.Tracks??new List<TrackSign>();
            // Detailed marks arrive chronologically with NextTrackId. Coarse
            // samples stay derived from passages and are never inserted here.
            if(state.Tracks.Count<TrackCapacity){state.Tracks.Add(sign);state.TrackWriteIndex=0;}
            else{state.Tracks[state.TrackWriteIndex]=sign;state.TrackWriteIndex=(state.TrackWriteIndex+1)%TrackCapacity;}
            return true;
        }
        static double WeatherLoss(double age,double lifetime,double rainMm,double snowWaterMm,double windMpsDays,double rainRate,double windRate)
        {
            if(!ItemUseRules.Finite(age)||!ItemUseRules.Finite(rainMm)||rainMm<0||!ItemUseRules.Finite(snowWaterMm)||snowWaterMm<0||!ItemUseRules.Finite(windMpsDays)||windMpsDays<0)throw new ArgumentException("Invalid evidence exposure.");
            if(age<0||age>=lifetime)return 0;
            return (1-age/lifetime)*Math.Exp(-rainMm*rainRate-snowWaterMm*.8-windMpsDays*windRate);
        }
        /// <summary>Gameplay legibility priors, not forensic dating. Solar age is
        /// independent of the weather-date interval supplied by the caller.</summary>
        public static double Visibility(TrackSign sign,double solarDays,double rainMm,double snowWaterMm,double windMpsDays=0)
        {
            double life=sign.Substrate==TrackSubstrate.Mud?7:sign.Substrate==TrackSubstrate.Soil?5:sign.Substrate==TrackSubstrate.Sand?3:2;
            double wind=sign.Substrate==TrackSubstrate.Snow||sign.Substrate==TrackSubstrate.Sand?.12:.02;
            return sign.Strength*WeatherLoss(solarDays-sign.CreatedDays,life,rainMm,snowWaterMm,windMpsDays,.08,wind);
        }
        public static double Visibility(BloodSign sign,double solarDays,double rainMm,double snowWaterMm,double windMpsDays=0)
            =>WeatherLoss(solarDays-sign.CreatedDays,MaximumBloodAgeDays,rainMm,snowWaterMm,windMpsDays,.16,.005);
        public static bool CanPool(BloodSign a,BloodSign b,double radiusM,double distanceM=.15)
            =>a!=null&&b!=null&&a.SourceId!=0&&a.SourceId==b.SourceId&&a.Species==b.Species&&a.Kind==b.Kind&&a.CaveSystemId==b.CaveSystemId&&
              (a.CaveSystemId==0||Math.Abs(a.CaveFloorElevationM-b.CaveFloorElevationM)<.1)&&(a.Position-b.Position).Length*radiusM<distanceM;
    }
}
