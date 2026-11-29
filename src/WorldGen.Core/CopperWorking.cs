using System;
using System.Collections.Generic;

namespace WorldGen.Core
{
    public enum CopperProduct { Awl,FlatAxe,Sword }
    [Serializable] public sealed class CopperPiece
    {
        public double CopperKg,TemperatureC=20,Hardness,WorkSeconds;
        public bool Ore,Crushed,Cracked;
        public CopperPiece Copy()=>(CopperPiece)MemberwiseClone();
        public void Validate(double massKg)
        {
            if(!CopperWorking.Nonnegative(CopperKg)||CopperKg<=0||!double.IsFinite(massKg)||massKg<=0||CopperKg>massKg+1e-8||
                !CopperWorking.Temperature(TemperatureC)||!double.IsFinite(Hardness)||Hardness<0||Hardness>1||!CopperWorking.Nonnegative(WorkSeconds)||Crushed&&!Ore||Ore&&CopperKg>massKg*.58+1e-8)
                throw new ArgumentException("Invalid copper-bearing piece.");
        }
    }
    [Serializable] public sealed class CharcoalBatch
    {
        public double WoodInputKg,WoodKg,CharcoalProducedKg,CollectedKg,VolatileLossKg,ProcessSeconds,TemperatureC=20;
        public CharcoalBatch Copy()=>(CharcoalBatch)MemberwiseClone();
        public void Validate()
        {
            if(!CopperWorking.Nonnegative(WoodInputKg)||WoodInputKg>20||!CopperWorking.Nonnegative(WoodKg)||!CopperWorking.Nonnegative(CharcoalProducedKg)||
                !CopperWorking.Nonnegative(CollectedKg)||CollectedKg>CharcoalProducedKg+1e-8||!CopperWorking.Nonnegative(VolatileLossKg)||!CopperWorking.Nonnegative(ProcessSeconds)||ProcessSeconds>21600||!CopperWorking.Temperature(TemperatureC)||
                Math.Abs(WoodInputKg-WoodKg-CharcoalProducedKg-VolatileLossKg)>1e-7*Math.Max(1,WoodInputKg))throw new ArgumentException("Invalid charcoal batch mass ledger.");
        }
    }
    [Serializable] public sealed class CopperHearth
    {
        public double ChargedCopperKg,OreCopperKg,GangueKg,MetalKg,MoldCopperKg,RecoveredCopperKg,LostCopperKg;
        public double CharcoalKg,CharcoalLoadedKg,CharcoalBurnedKg,ThermalMassKg,TemperatureC=20,MoldTemperatureC=20,ReductionSeconds;
        public bool Burning;
        public CopperProduct MoldProduct;
        public string MoldId="";
        public CharcoalBatch Charcoal;
        public LaterHearth Later;
        public List<Possession> Gear=new List<Possession>();
        public bool Lined,Covered,CharcoalCovered,CharcoalLit;
        public double LastCampSeconds=-1,AirUntilCampSeconds,AirRate=.8;
        public IEnumerable<Possession> OwnedMaterials()=>Gear??(IEnumerable<Possession>)Array.Empty<Possession>();
        public double StoredMassKg
        {
            get{double mass=ThermalMassKg+CharcoalKg+MoldCopperKg;foreach(var p in OwnedMaterials())mass+=p.MassKg;if(Charcoal!=null)mass+=Charcoal.WoodKg+Math.Max(0,Charcoal.CharcoalProducedKg-Charcoal.CollectedKg);return mass;}
        }
        public CopperHearth Copy(){var s=(CopperHearth)MemberwiseClone();s.Charcoal=Charcoal?.Copy();s.Later=Later?.Copy();s.Gear=new List<Possession>();foreach(var p in OwnedMaterials())s.Gear.Add(p.Copy());return s;}
        public void Validate()
        {
            foreach(double n in new[]{ChargedCopperKg,OreCopperKg,GangueKg,MetalKg,MoldCopperKg,RecoveredCopperKg,LostCopperKg,CharcoalKg,CharcoalLoadedKg,CharcoalBurnedKg,ThermalMassKg,ReductionSeconds})
                if(!CopperWorking.Nonnegative(n))throw new ArgumentException("Invalid copper hearth quantity.");
            if(!CopperWorking.Temperature(TemperatureC)||!CopperWorking.Temperature(MoldTemperatureC)||!Enum.IsDefined(typeof(CopperProduct),MoldProduct)||CharcoalKg>5+1e-8||ThermalMassKg>10+1e-8||
                Math.Abs(ChargedCopperKg-OreCopperKg-MetalKg-MoldCopperKg-RecoveredCopperKg-LostCopperKg)>1e-7*Math.Max(1,ChargedCopperKg)||
                Math.Abs(CharcoalLoadedKg-CharcoalKg-CharcoalBurnedKg)>1e-7*Math.Max(1,CharcoalLoadedKg)||MoldId==null||MoldCopperKg>0&&(string.IsNullOrEmpty(MoldId)||!Enum.IsDefined(typeof(CopperProduct),MoldProduct)||MoldCopperKg>CopperWorking.MaximumCastingKg(MoldProduct)+1e-8))
                throw new ArgumentException("Invalid copper hearth mass or casting ledger.");
            Charcoal?.Validate();
            Later?.Validate();
            if(Later!=null&&Later.StoredMassKg>ThermalMassKg+1e-7)throw new ArgumentException("Later charge exceeds the hearth's actual stored mass.");
            if(!double.IsFinite(LastCampSeconds)||LastCampSeconds< -1||!NonnegativeClock(AirUntilCampSeconds)||!double.IsFinite(AirRate)||AirRate<0||AirRate>1)throw new ArgumentException("Invalid workshop care clocks.");
            Gear=Gear??new List<Possession>();var ids=new HashSet<string>();foreach(var p in Gear)
            {if(p==null||string.IsNullOrEmpty(p.Id)||!ids.Add(p.Id)||!double.IsFinite(p.MassKg)||p.MassKg<=0)throw new ArgumentException("Invalid owned copper-working gear.");CopperCrafting.ValidateItem(p);}
        }
        static bool NonnegativeClock(double n)=>double.IsFinite(n)&&n>=0;
    }
    /// <summary>Physical process seconds, NOT solar/calendar days. One caller
    /// owns clock conversion. Analytic constant-condition intervals split only
    /// at temperature thresholds/fuel exhaustion, never by days or frames.</summary>
    public static class CopperWorking
    {
        public const double MeltingC=1084,MaximumChargeKg=10,CharcoalYield=.25;
        public static bool Nonnegative(double n)=>double.IsFinite(n)&&n>=0;
        public static bool Temperature(double n)=>double.IsFinite(n)&&n>=-100&&n<=1600;
        static void Interval(double seconds){if(!Nonnegative(seconds)||seconds>1e12)throw new ArgumentOutOfRangeException(nameof(seconds));}
        static void Conditions(double ambient,double air){if(!Temperature(ambient)||!double.IsFinite(air)||air<0||air>1)throw new ArgumentException("Invalid hearth conditions.");}
        static double Relax(double initial,double target,double seconds,double tau)=>target+(initial-target)*Math.Exp(-seconds/tau);
        static double Crossing(double initial,double target,double threshold,double tau)
        {
            double ratio=(threshold-target)/(initial-target);
            return ratio>0&&ratio<1?-tau*Math.Log(ratio):double.NaN;
        }
        static double Above(double initial,double target,double threshold,double seconds,double tau)
        {
            double end=Relax(initial,target,seconds,tau);
            if(initial>=threshold&&end>=threshold)return seconds;
            if(initial<threshold&&end<threshold)return 0;
            double cross=Crossing(initial,target,threshold,tau);
            return initial<threshold?seconds-cross:cross;
        }
        public static bool ColdWork(CopperPiece piece,double seconds)
        {
            Interval(seconds);if(piece==null||piece.Ore||piece.Cracked||piece.TemperatureC>180)return false;
            piece.WorkSeconds+=seconds;piece.Hardness=Math.Min(1,piece.Hardness+seconds/1200);
            if(piece.Hardness>.96)piece.Cracked=true;
            return !piece.Cracked;
        }
        public static void Anneal(CopperPiece piece,double seconds,double heatTemperatureC)
        {
            Interval(seconds);Conditions(heatTemperatureC,0);if(piece==null)return;
            double exposure=Above(piece.TemperatureC,heatTemperatureC,450,seconds,60);
            piece.TemperatureC=Relax(piece.TemperatureC,heatTemperatureC,seconds,60);
            if(!piece.Ore)piece.Hardness*=Math.Exp(-exposure/120);
            // Annealing softens metal; it cannot close an existing fracture.
        }
        static void MixCold(CopperHearth s,double mass,double ambient)
        {
            double old=s.ThermalMassKg+.6;
            s.TemperatureC=ambient+(s.TemperatureC-ambient)*old/(old+mass);s.ThermalMassKg+=mass;
        }
        public static double LoadMetal(CopperHearth s,double copperKg,double ambientC=20)
        {
            Conditions(ambientC,0);if(s==null||!Nonnegative(copperKg))throw new ArgumentException("Invalid copper charge.");
            double accepted=Math.Min(copperKg,Math.Max(0,MaximumChargeKg-s.ThermalMassKg));
            MixCold(s,accepted,ambientC);s.ChargedCopperKg+=accepted;s.MetalKg+=accepted;return accepted;
        }
        public static double LoadOre(CopperHearth s,double oreMassKg,double containedCopperKg,bool crushed,double ambientC=20)
        {
            Conditions(ambientC,0);if(s==null||!Nonnegative(oreMassKg)||!Nonnegative(containedCopperKg)||containedCopperKg>oreMassKg*.58+1e-8)throw new ArgumentException("Invalid carbonate copper ore.");
            if(!crushed||oreMassKg<=0||containedCopperKg<=0)return 0;
            double accepted=Math.Min(oreMassKg,Math.Max(0,MaximumChargeKg-s.ThermalMassKg)),copper=containedCopperKg*accepted/oreMassKg;
            MixCold(s,accepted,ambientC);s.ChargedCopperKg+=copper;s.OreCopperKg+=copper;s.GangueKg+=accepted-copper;return accepted;
        }
        public static double LoadCharcoal(CopperHearth s,double kg)
        {
            if(s==null||!Nonnegative(kg))throw new ArgumentException("Invalid charcoal fuel.");
            double accepted=Math.Min(kg,Math.Max(0,5-s.CharcoalKg));s.CharcoalKg+=accepted;s.CharcoalLoadedKg+=accepted;return accepted;
        }
        public static bool Ignite(CopperHearth s,bool liveIgnition)
        {if(s==null||!liveIgnition||s.CharcoalKg<=0)return false;s.Burning=true;return true;}
        static void Reaction(CopperHearth s,double seconds,double reduction,double oxidation)
        {
            double ore=s.OreCopperKg,metal=s.MetalKg,reduced=ore*(1-Math.Exp(-reduction*seconds));
            double survive=Math.Exp(-oxidation*seconds),feed;
            if(Math.Abs(oxidation-reduction)<1e-12)feed=ore*reduction*seconds*survive;
            else feed=ore*reduction*(Math.Exp(-reduction*seconds)-survive)/(oxidation-reduction);
            double after=Math.Max(0,metal*survive+feed);
            s.OreCopperKg=Math.Max(0,ore-reduced);s.MetalKg=after;s.LostCopperKg+=Math.Max(0,metal+reduced-after);
            if(reduction>0)s.ReductionSeconds+=seconds;
        }
        static void Heat(CopperHearth s,double seconds,double target,double air,bool reducing,bool fueled)
        {
            if(seconds<=0)return;
            double initial=s.TemperatureC,tau=120+60*s.ThermalMassKg;
            var cuts=new List<double>{0,seconds};
            foreach(double threshold in new[]{700d,850d}){double crossing=Crossing(initial,target,threshold,tau);if(crossing>0&&crossing<seconds)cuts.Add(crossing);}
            cuts.Sort();
            for(int i=1;i<cuts.Count;i++)
            {
                double span=cuts[i]-cuts[i-1],temperature=Relax(initial,target,(cuts[i]+cuts[i-1])*.5,tau);
                double reduction=fueled&&reducing&&air>=.25&&air<=.9&&temperature>=850?.0005:0;
                double oxidation=temperature>=700?(reducing&&air<=.93?.000005:.00008):0;
                Reaction(s,span,reduction,oxidation);
            }
            s.TemperatureC=Relax(initial,target,seconds,tau);
        }
        public static void Advance(CopperHearth s,double seconds,double ambientC,double air,bool covered,bool crucibleReady,bool nozzleReady)
        {
            Interval(seconds);Conditions(ambientC,air);if(s==null||seconds==0)return;
            s.MoldTemperatureC=Relax(s.MoldTemperatureC,ambientC,seconds,180);
            double effectiveAir=nozzleReady?air:0,burnRate=.00012+.00024*effectiveAir;
            double burning=s.Burning?Math.Min(seconds,s.CharcoalKg/burnRate):0;
            if(burning>0)
            {
                double spent=Math.Min(s.CharcoalKg,burning*burnRate);s.CharcoalKg=Math.Max(0,s.CharcoalKg-spent);s.CharcoalBurnedKg+=spent;
                // A bare domestic fire is not assigned a metallurgical temperature.
                // This is the separate charcoal-charge/air/lining process envelope.
                double target=Math.Min(1450,ambientC+560+760*effectiveAir);
                Heat(s,burning,target,effectiveAir,covered,true);
            }
            if(s.CharcoalKg<=1e-12)s.Burning=false;
            if(seconds>burning)Heat(s,seconds-burning,ambientC,0,covered,false);
            // Crucible readiness controls POUR, not whether a lined-pit ore
            // charge can reduce and melt. Both processes may share one charge.
        }
        public static double MinimumCastingKg(CopperProduct product)=>product==CopperProduct.Awl?.025:.25;
        public static double MaximumCastingKg(CopperProduct product)=>product==CopperProduct.Awl?.08:.8;
        public static string PourReason(CopperHearth s,string moldId,CopperProduct product,bool dryMold,bool crucibleReady,double requestedKg)
        {
            if(s==null||!Enum.IsDefined(typeof(CopperProduct),product)||!Nonnegative(requestedKg))return "Choose a copper charge and casting size.";
            if(!crucibleReady)return "Use a dry fired tempered-clay crucible.";
            if(string.IsNullOrEmpty(moldId)||!dryMold)return "Prepare a dry open stone mold.";
            if(s.MoldCopperKg>0)return "Cool and remove the existing casting first.";
            if(s.TemperatureC<MeltingC)return "The copper is not molten.";
            if(Math.Min(requestedKg,s.MetalKg)<MinimumCastingKg(product))return "There is not enough actual copper for this casting.";
            return "";
        }
        public static double Pour(CopperHearth s,string moldId,CopperProduct product,bool dryMold,bool crucibleReady,double requestedKg)
        {
            if(PourReason(s,moldId,product,dryMold,crucibleReady,requestedKg).Length>0)return 0;
            double kg=Math.Min(s.MetalKg,Math.Min(requestedKg,MaximumCastingKg(product)));
            s.MetalKg-=kg;s.MoldCopperKg=kg;s.MoldTemperatureC=s.TemperatureC;s.MoldProduct=product;s.MoldId=moldId;s.ThermalMassKg=Math.Max(0,s.ThermalMassKg-kg);return kg;
        }
        public static double RecoverMetal(CopperHearth s,double requestedKg)
        {
            if(s==null||!Nonnegative(requestedKg)||s.TemperatureC>80||s.MetalKg<.00001)return 0;
            double kg=Math.Min(requestedKg,s.MetalKg);if(kg<.00001)return 0;s.MetalKg-=kg;s.RecoveredCopperKg+=kg;s.ThermalMassKg=Math.Max(0,s.ThermalMassKg-kg);return kg;
        }
        public static double TakeCasting(CopperHearth s,out CopperProduct product)
        {
            product=s?.MoldProduct??CopperProduct.Awl;if(s==null||s.MoldCopperKg<=0||s.MoldTemperatureC>80)return 0;
            double kg=s.MoldCopperKg;s.MoldCopperKg=0;s.RecoveredCopperKg+=kg;s.MoldId="";return kg;
        }
        public static bool EmptyResidue(CopperHearth s)
        {
            if(s==null||s.TemperatureC>80||s.MoldCopperKg>0||s.MetalKg>=.001||s.Later?.StoredMassKg>1e-8)return false;
            s.LostCopperKg+=s.MetalKg+s.OreCopperKg;s.MetalKg=s.OreCopperKg=s.GangueKg=s.ThermalMassKg=0;return true;
        }
        public static bool StartCharcoal(CopperHearth s,double dryWoodKg)
        {
            if(s==null||!Nonnegative(dryWoodKg)||dryWoodKg<=0||dryWoodKg>20||s.Charcoal!=null&&(s.Charcoal.WoodKg>1e-8||s.Charcoal.CharcoalProducedKg-s.Charcoal.CollectedKg>1e-8))return false;
            s.Charcoal=new CharcoalBatch{WoodInputKg=dryWoodKg,WoodKg=dryWoodKg};return true;
        }
        public static void AdvanceCharcoal(CharcoalBatch batch,double seconds,double ambientC,bool heat,bool covered)
        {
            Interval(seconds);Conditions(ambientC,0);if(batch==null||seconds==0)return;
            double target=heat?(covered?450:650):ambientC,active=heat?Above(batch.TemperatureC,target,300,seconds,170):0;
            batch.TemperatureC=Relax(batch.TemperatureC,target,seconds,170);
            active=Math.Min(active,Math.Max(0,21600-batch.ProcessSeconds));batch.ProcessSeconds+=active;
            // Finish the small asymptotic tail after six hot process hours,
            // so a finite batch can actually be emptied and reused.
            double wood=batch.ProcessSeconds>=21600?batch.WoodKg:batch.WoodKg*(1-Math.Exp(-active/5400));batch.WoodKg-=wood;
            double charcoal=covered?wood*CharcoalYield:0;batch.CharcoalProducedKg+=charcoal;batch.VolatileLossKg+=wood-charcoal;
        }
        public static double TakeCharcoal(CharcoalBatch batch,double requestedKg)
        {
            if(batch==null||!Nonnegative(requestedKg)||batch.TemperatureC>80)return 0;
            double kg=Math.Min(requestedKg,Math.Max(0,batch.CharcoalProducedKg-batch.CollectedKg));if(kg<.00001)return 0;batch.CollectedKg+=kg;return kg;
        }
    }
}
