using System;
namespace WorldGen.Core
{
    [Serializable] public sealed class LaterMetalPiece
    {
        public double CopperKg,TinKg,IronKg,TemperatureC=20,SteelQuality;
        public bool Ore,Prepared;
        public double MetalKg=>CopperKg+TinKg+IronKg;
        public LaterMetalPiece Copy()=>(LaterMetalPiece)MemberwiseClone();
        public void Scale(double fraction){CopperKg*=fraction;TinKg*=fraction;IronKg*=fraction;}
        public void Validate(double mass)
        {
            if(!CopperWorking.Nonnegative(CopperKg)||!CopperWorking.Nonnegative(TinKg)||!CopperWorking.Nonnegative(IronKg)||MetalKg<=0||MetalKg>mass+1e-7||
                !CopperWorking.Temperature(TemperatureC)||!double.IsFinite(SteelQuality)||SteelQuality<0||SteelQuality>1||Ore&&MetalKg>mass*.75+1e-7)
                throw new ArgumentException("Invalid later metal piece or ore content.");
        }
    }
    [Serializable] public sealed class LaterHearth
    {
        public double CopperInputKg,TinInputKg,IronInputKg,CopperKg,TinKg,IronKg,TinOreKg,IronOreKg,SlagKg;
        public double CopperRecoveredKg,TinRecoveredKg,IronRecoveredKg,CopperLostKg,TinLostKg,IronLostKg,SteelSeconds,ForgeSeconds;
        public PossessionKind ForgeKind=PossessionKind.IronBar;
        public LaterHearth Copy()=>(LaterHearth)MemberwiseClone();
        public double StoredMassKg=>CopperKg+TinKg+IronKg+TinOreKg+IronOreKg+SlagKg;
        public void Validate()
        {
            foreach(double n in new[]{CopperInputKg,TinInputKg,IronInputKg,CopperKg,TinKg,IronKg,TinOreKg,IronOreKg,SlagKg,CopperRecoveredKg,TinRecoveredKg,IronRecoveredKg,CopperLostKg,TinLostKg,IronLostKg,SteelSeconds,ForgeSeconds})
                if(!CopperWorking.Nonnegative(n))throw new ArgumentException("Invalid later hearth quantity.");
            if(Math.Abs(CopperInputKg-CopperKg-CopperRecoveredKg-CopperLostKg)>1e-7*Math.Max(1,CopperInputKg)||
                Math.Abs(TinInputKg-TinKg-TinOreKg-TinRecoveredKg-TinLostKg)>1e-7*Math.Max(1,TinInputKg)||
                Math.Abs(IronInputKg-IronKg-IronOreKg-IronRecoveredKg-IronLostKg)>1e-7*Math.Max(1,IronInputKg)||!Enum.IsDefined(typeof(PossessionKind),ForgeKind))
                throw new ArgumentException("Later metal charge does not conserve its actual copper, tin and iron.");
        }
    }
    // The existing finite charcoal hearth owns heat and fuel. This adds only
    // element balances and the solid-state bloom/forge and alloying operations.
    public static class LaterMetallurgy
    {
        static double Above(double initial,double target,double threshold,double seconds,double tau)
        {
            double end=target+(initial-target)*Math.Exp(-seconds/tau);
            if(initial>=threshold&&end>=threshold)return seconds;if(initial<threshold&&end<threshold)return 0;
            double crossing=-tau*Math.Log((threshold-target)/(initial-target));return initial<threshold?seconds-crossing:crossing;
        }
        public static double Load(CopperHearth hearth,Possession source,double requestedKg,double ambient=20)
        {
            var piece=source?.LaterMetal;if(hearth==null||piece==null||!CopperWorking.Nonnegative(requestedKg)||!CopperWorking.Temperature(ambient))return 0;
            piece.Validate(source.MassKg);
            // Iron oxide roasting is part of the hot bloomery charge; tin is
            // physically crushed/sorted first to expose the cassiterite.
            if(piece.Ore&&!piece.Prepared&&piece.IronKg<=0)return 0;
            var s=hearth.Later??(hearth.Later=new LaterHearth());double oldIron=s.IronKg;
            bool iron=piece.IronKg>0;
            if(iron&&(s.CopperKg+s.TinKg+s.TinOreKg>1e-8)||!iron&&(s.IronKg+s.IronOreKg>1e-8))return 0;
            double kg=Math.Min(source.MassKg,Math.Min(requestedKg,Math.Max(0,10-hearth.ThermalMassKg)));if(kg<=0)return 0;
            double fraction=kg/source.MassKg,cu=piece.CopperKg*fraction,tin=piece.TinKg*fraction,fe=piece.IronKg*fraction;
            double old=hearth.ThermalMassKg+.6;hearth.TemperatureC=ambient+(hearth.TemperatureC-ambient)*old/(old+kg);hearth.ThermalMassKg+=kg;
            s.CopperInputKg+=cu;s.TinInputKg+=tin;s.IronInputKg+=fe;s.CopperKg+=cu;
            if(piece.Ore){s.TinOreKg+=tin;s.IronOreKg+=fe;}else{s.TinKg+=tin;s.IronKg+=fe;}
            s.SlagKg+=Math.Max(0,kg-cu-tin-fe);if(!piece.Ore&&fe>0)s.SteelSeconds=(oldIron*s.SteelSeconds+fe*piece.SteelQuality*7200)/Math.Max(1e-12,oldIron+fe);
            return kg;
        }
        public static double TransferCopper(CopperHearth hearth,double requestedKg)
        {
            if(hearth==null||!CopperWorking.Nonnegative(requestedKg)||hearth.TemperatureC>80)return 0;
            var s=hearth.Later??(hearth.Later=new LaterHearth());if(s.IronKg+s.IronOreKg>1e-8)return 0;
            double kg=Math.Min(requestedKg,hearth.MetalKg);hearth.MetalKg-=kg;hearth.RecoveredCopperKg+=kg;s.CopperInputKg+=kg;s.CopperKg+=kg;return kg;
        }
        public static void Advance(CopperHearth hearth,double seconds,double ambient,double air,bool covered,bool crucible,bool nozzle,bool forging=false)
        {
            if(hearth==null)return;
            double initial=hearth.TemperatureC,tau=120+60*hearth.ThermalMassKg,effective=nozzle?air:0;
            double burning=hearth.Burning?Math.Min(seconds,hearth.CharcoalKg/(.00012+.00024*effective)):0;
            CopperWorking.Advance(hearth,seconds,ambient,air,covered,crucible,nozzle);
            var s=hearth.Later;if(s==null||burning<=0||effective<.65||!covered)return;
            double target=Math.Min(1450,ambient+560+760*effective);
            double tinTime=Above(initial,target,850,burning,tau),ironTime=Above(initial,target,1100,burning,tau);
            double tin=s.TinOreKg*(1-Math.Exp(-tinTime/2400)),iron=s.IronOreKg*(1-Math.Exp(-ironTime/3600));
            s.TinOreKg-=tin;s.TinKg+=tin*.85;s.TinLostKg+=tin*.15;s.SlagKg+=tin*.15;
            double oldIron=s.IronKg;s.IronOreKg-=iron;s.IronKg+=iron*.8;s.IronLostKg+=iron*.2;s.SlagKg+=iron*.2;
            if(iron>0)s.SteelSeconds*=oldIron/Math.Max(1e-12,s.IronKg);
            if(s.IronKg>0)
            {
                if(s.ForgeKind==PossessionKind.SteelBar)s.SteelSeconds=Math.Min(7200,s.SteelSeconds+ironTime);
                if(forging)s.ForgeSeconds+=Above(initial,target,700,burning,tau);
            }
        }
        public static double ForgeMass(PossessionKind kind)=>kind==PossessionKind.IronNails?.15:kind==PossessionKind.IronAxeHead?.55:kind==PossessionKind.IronSaw?.6:kind==PossessionKind.IronTongs?.7:kind==PossessionKind.MetalHelmet?1.5:kind==PossessionKind.MailShirt?5:kind==PossessionKind.IronSword||kind==PossessionKind.SteelSword?1.1:.8;
        public static double ForgeWork(PossessionKind kind)=>kind==PossessionKind.MailShirt?28800:kind==PossessionKind.SteelBar?7200:kind==PossessionKind.MetalHelmet?7200:kind==PossessionKind.IronSword||kind==PossessionKind.SteelSword?5400:1800;
        public static bool ForgeProduct(PossessionKind kind)=>kind==PossessionKind.IronBar||kind==PossessionKind.SteelBar||kind==PossessionKind.IronAxeHead||kind==PossessionKind.IronSword||kind==PossessionKind.SteelSword||kind==PossessionKind.IronHammer||kind==PossessionKind.IronTongs||kind==PossessionKind.IronSaw||kind==PossessionKind.IronNails||kind==PossessionKind.MetalHelmet||kind==PossessionKind.MailShirt;
        public static string ForgeReason(CopperHearth hearth,PossessionKind kind)
        {
            var s=hearth?.Later;if(s==null||!ForgeProduct(kind))return "Load an actual iron bloom or iron stock first.";
            if(s.IronKg<ForgeMass(kind))return "This work requires "+ForgeMass(kind).ToString("0.##")+" kg of reduced iron.";
            if(kind==PossessionKind.SteelSword&&s.SteelSeconds<5400)return "Carburize an actual steel bar before forging a steel sword.";
            return "";
        }
        public static void BeginForge(CopperHearth hearth,PossessionKind kind)
        {if(hearth?.Later==null||!ForgeProduct(kind))return;if(hearth.Later.ForgeKind!=kind)hearth.Later.ForgeSeconds=0;hearth.Later.ForgeKind=kind;}
        public static Possession TakeForge(CopperHearth hearth,V position)
        {
            var s=hearth?.Later;if(s==null||ForgeReason(hearth,s.ForgeKind).Length>0||s.ForgeSeconds<ForgeWork(s.ForgeKind)||hearth.TemperatureC<700||s.ForgeKind==PossessionKind.SteelBar&&s.SteelSeconds<5400)return null;
            double mass=ForgeMass(s.ForgeKind),quality=s.SteelSeconds/7200;var result=Create(s.ForgeKind,mass,position,0,0,mass,hearth.TemperatureC,quality);
            s.IronKg-=mass;s.IronRecoveredKg+=mass;s.ForgeSeconds=0;hearth.ThermalMassKg=Math.Max(0,hearth.ThermalMassKg-mass);return result;
        }
        public static string CastReason(CopperHearth hearth,PossessionKind kind,Possession mold,Possession crucible)
        {
            var s=hearth?.Later;if(s==null||kind!=PossessionKind.BronzeMetal&&kind!=PossessionKind.BronzeAxeHead&&kind!=PossessionKind.BronzeSword)return "Choose bronze stock or a bronze casting.";
            if(!CopperCrafting.CrucibleReady(crucible))return "Install a dry fired crucible.";
            var shape=kind==PossessionKind.BronzeSword?CopperProduct.Sword:CopperProduct.FlatAxe;
            if(!CopperCrafting.MoldReady(mold,shape))return "Install a dry stone mold matching this casting.";
            if(hearth.TemperatureC<1084)return "Melt the real copper and tin charge first.";
            double mass=s.CopperKg+s.TinKg,fraction=mass>0?s.TinKg/mass:0,wanted=kind==PossessionKind.BronzeSword?1.1:kind==PossessionKind.BronzeAxeHead?.55:.25;
            if(mass<wanted)return "The finite metal charge is too small for this casting.";
            return fraction<.08||fraction>.18?"Mix actual copper and tin to between eight and eighteen percent tin by mass.":"";
        }
        public static Possession Cast(CopperHearth hearth,PossessionKind kind,Possession mold,Possession crucible,V position)
        {
            if(CastReason(hearth,kind,mold,crucible).Length>0)return null;var s=hearth.Later;
            double mass=kind==PossessionKind.BronzeSword?1.1:kind==PossessionKind.BronzeAxeHead?.55:.25,fraction=s.TinKg/(s.CopperKg+s.TinKg),tin=mass*fraction,cu=mass-tin;
            s.CopperKg-=cu;s.TinKg-=tin;s.CopperRecoveredKg+=cu;s.TinRecoveredKg+=tin;hearth.ThermalMassKg=Math.Max(0,hearth.ThermalMassKg-mass);
            return Create(kind,mass,position,cu,tin,0,hearth.TemperatureC);
        }
        public static Possession Recover(CopperHearth hearth,PossessionKind kind,V position)
        {
            var s=hearth?.Later;if(s==null||hearth.TemperatureC>80)return null;
            if(kind==PossessionKind.BronzeMetal)
            {
                double available=s.CopperKg+s.TinKg;if(available<.005)return null;double fraction=s.TinKg/available;
                if(fraction<.08||fraction>.18)return null;double alloy=Math.Min(.25,available),tinPart=alloy*fraction,cuPart=alloy-tinPart;
                s.CopperKg-=cuPart;s.TinKg-=tinPart;s.CopperRecoveredKg+=cuPart;s.TinRecoveredKg+=tinPart;hearth.ThermalMassKg=Math.Max(0,hearth.ThermalMassKg-alloy);
                return Create(kind,alloy,position,cuPart,tinPart,0,hearth.TemperatureC);
            }
            double mass=kind==PossessionKind.TinMetal?Math.Min(.1,s.TinKg):kind==PossessionKind.IronBloom?Math.Min(2,s.IronKg):0;if(mass<.005)return null;
            double tin=kind==PossessionKind.TinMetal?mass:0,iron=kind==PossessionKind.IronBloom?mass:0;
            s.TinKg-=tin;s.IronKg-=iron;s.TinRecoveredKg+=tin;s.IronRecoveredKg+=iron;hearth.ThermalMassKg=Math.Max(0,hearth.ThermalMassKg-mass);
            return Create(kind,mass,position,0,tin,iron,hearth.TemperatureC,s.SteelSeconds/7200);
        }
        public static bool EmptyResidue(CopperHearth hearth)
        {
            var s=hearth?.Later;if(s==null)return true;if(hearth.TemperatureC>80||s.CopperKg+s.TinKg+s.IronKg>=.005)return false;
            s.CopperLostKg+=s.CopperKg;s.TinLostKg+=s.TinKg+s.TinOreKg;s.IronLostKg+=s.IronKg+s.IronOreKg;
            hearth.ThermalMassKg=Math.Max(0,hearth.ThermalMassKg-s.StoredMassKg);s.CopperKg=s.TinKg=s.IronKg=s.TinOreKg=s.IronOreKg=s.SlagKg=0;s.ForgeSeconds=s.SteelSeconds=0;return true;
        }
        public static Possession Create(PossessionKind kind,double mass,V position,double copper,double tin,double iron,double temperature=20,double steel=0)
        {
            var item=PortableTechnology.Create(kind,position);Foraging.Resize(item,mass);
            item.LaterMetal=new LaterMetalPiece{CopperKg=copper,TinKg=tin,IronKg=iron,TemperatureC=temperature,SteelQuality=D.Clamp(steel)};
            item.Tint=iron>0?new V(.38,.4,.42):tin>0&&copper>0?new V(.64,.44,.18):new V(.64,.66,.65);return item;
        }
    }
}
