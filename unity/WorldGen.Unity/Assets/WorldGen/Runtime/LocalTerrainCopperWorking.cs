using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WorldGen.Core;

public sealed partial class LocalTerrainExplorer
{
    CampObject copperCareCamp;WorldToolWork copperCareWork;double copperCareProcessed;PossessionKind? copperCareForgeKind;
    int copperSurveyCursor;
    sealed class CopperScene {public GameObject Root,Parent;public int Signature;}
    readonly Dictionary<string,CopperScene> copperScenes=new Dictionary<string,CopperScene>();
    bool CopperReach(CampObject c)=>c!=null&&Camp.Objects.Contains(c)&&PlayerCampSpace(c)&&(c.Position-Position).Length*frame.RadiusM<4;
    Possession[] CopperAvailable()=>CraftAccessible().Where(p=>!Inventory.Crafts.Any(j=>PortableCrafting.Affects(j,p.Id))).ToArray();
    Possession CopperDigTool()=>CopperAvailable().FirstOrDefault(p=>p.Kind==PossessionKind.DiggingStick&&ItemUseRules.Condition(p)>0);
    Possession CopperPipe()=>CopperAvailable().FirstOrDefault(p=>p.Kind==PossessionKind.LeatherBellows&&ItemUseRules.Condition(p)>0)??CopperAvailable().FirstOrDefault(p=>p.Kind==PossessionKind.ReedBundle&&p.HeightM>=.35&&p.MassKg>=.03);
    Possession CopperGear(CampObject c,PossessionKind kind)=>c?.Copper?.Gear?.FirstOrDefault(p=>p.Kind==kind);
    bool CopperLiveIgnition(CampObject c)=>c.Burning&&c.FuelKg>0||c.EmberSeconds>0&&c.AshKg>.001||CopperAvailable().Any(PortableFire.Burning);
    void OwnCopperGear(CampObject c,Possession item)
    {
        item.Place=PossessionPlace.CampStorage;item.CampOwner=c.Id;item.ContainerId="";item.Position=c.Position;item.CaveSystemId=c.CaveSystemId;item.CaveFloorElevationM=c.CaveFloorElevationM;
        item.GroundMoving=false;item.InFlight=false;c.Copper.Gear.Add(item);RefreshChangedPossession(item);InvalidateCampVisual(c);campUpdateAt=0;
    }
    Possession CopperTakeMass(Possession source,double kg)
    {
        if(source==null||kg<=0||!AccessiblePossession(source))return null;
        if(Inventory.Find(source.Id)==null&&!MovePossession(source.Id,PossessionPlace.Ground))return null;
        var actual=Inventory.Find(source.Id);if(actual==null)return null;WitnessPropertyUse(actual);
        if(kg>=actual.MassKg-1e-8)return TakeCampMaterial(actual);
        double old=actual.MassKg,take=Math.Min(kg,old);var portion=actual.Copy();portion.Id="copper-stock-"+Guid.NewGuid().ToString("N");portion.ContainerId="";
        Foraging.Resize(portion,take);Foraging.Resize(actual,old-take);
        if(actual.Copper!=null){portion.Copper.CopperKg=actual.Copper.CopperKg*take/old;actual.Copper.CopperKg*=actual.MassKg/old;}
        if(actual.LaterMetal!=null){portion.LaterMetal.Scale(take/old);actual.LaterMetal.Scale(actual.MassKg/old);}
        RefreshChangedPossession(actual);return portion;
    }
    bool CopperHave(Func<Possession,bool> accepts,double kg)=>CopperAvailable().Where(accepts).Sum(p=>p.MassKg)+1e-8>=kg;
    bool CopperDepositMass(CampObject c,Func<Possession,bool> accepts,double kg)
    {
        if(!CopperHave(accepts,kg))return false;
        foreach(var source in CopperAvailable().Where(accepts).OrderBy(p=>p.Id))
        {
            var part=CopperTakeMass(source,Math.Min(kg,source.MassKg));if(part==null)return false;
            kg-=part.MassKg;OwnCopperGear(c,part);if(kg<1e-8)return true;
        }
        return false;
    }
    void CopperWork(CampObject c,string label,double seconds,Action complete,Possession tool=null)
    {
        tool=tool??CopperDigTool();if(!CopperReach(c)||tool==null){InventoryFeedback("Stand beside the hearth with a usable digging stick.");return;}
        if(Inventory.Find(tool.Id)==null&&!MovePossession(tool.Id,PossessionPlace.Ground))return;
        BeginWorldToolWork(tool,label,seconds,()=>{if(!CopperReach(c))return;WitnessPropertyUse(null,c);complete();campUpdateAt=0;InvalidateCampVisual(c);});campMenu=null;CaptureMouse();
    }
    string CopperLineReason(CampObject c)
    {
        if(c?.Kind!=CampKind.Fire||!CopperReach(c))return "Stand beside an existing hearth.";
        if(!PlayerMayUseCamp(c))return "Use your own hearth.";
        if(c.Copper?.Lined==true)return "The hearth is already lined.";
        if(CopperDigTool()==null)return "Bring a digging stick to prepare the lined hearth.";
        if(!CopperHave(p=>p.Kind==PossessionKind.RawClay,2)||!CopperHave(StoneCrafting.Rock,3))return "Bring two kilograms of clay and three kilograms of real stones.";
        return "";
    }
    void BeginCopperLining(CampObject c)
    {
        string why=CopperLineReason(c);if(why.Length>0){InventoryFeedback(why);return;}
        CopperWork(c,"Digging and lining a copper hearth",1200,()=>
        {
            if(CopperLineReason(c).Length>0)return;
            c.Copper=c.Copper??new CopperHearth();
            if(!CopperDepositMass(c,p=>p.Kind==PossessionKind.RawClay,2)||!CopperDepositMass(c,StoneCrafting.Rock,3))return;
            c.Copper.Lined=true;c.Copper.LastCampSeconds=Camp.SimulatedSeconds;InventoryFeedback("The clay-lined hearth is ready for owned gear, charcoal and a real copper charge.");
        });
    }
    void InstallCopperGear(CampObject c,Possession item)
    {
        if(!CopperReach(c)||c.Copper==null||item==null||!PlayerMayUseCamp(c))return;
        AdvanceCopperWorkshop(c);if(Math.Max(c.Copper.TemperatureC,c.Copper.MoldTemperatureC)>80){InventoryFeedback("Let the workshop cool before moving its gear.");return;}
        if(CopperGear(c,item.Kind)!=null)return;
        var owned=TakeCampMaterial(item);if(owned!=null)OwnCopperGear(c,owned);
    }
    void ReturnCopperGear(CampObject c,Possession gear)
    {
        if(!CopperReach(c)||c.Copper==null||gear==null||!PlayerMayUseCamp(c))return;AdvanceCopperWorkshop(c);
        if(Math.Max(c.Copper.TemperatureC,c.Copper.MoldTemperatureC)>80||gear.Id==c.Copper.MoldId&&c.Copper.MoldCopperKg>0){InventoryFeedback("Cool and recover the charge before removing its gear.");return;}
        if(!c.Copper.Gear.Remove(gear))return;gear.CampOwner=null;gear.Place=PossessionPlace.Ground;gear.Position=c.Position;
        ReceiveToolMaterial(gear);InvalidateCampVisual(c);campUpdateAt=0;
    }
    void LoadCopperStock(CampObject c,PossessionKind kind)
    {
        if(!CopperReach(c)||c.Copper==null||!PlayerMayUseCamp(c))return;AdvanceCopperWorkshop(c);var s=c.Copper;
        if(s.CharcoalLit||s.Charcoal?.WoodKg>1e-8){InventoryFeedback("Finish the charcoal batch before charging the copper hearth.");return;}
        var source=CopperAvailable().FirstOrDefault(p=>p.Kind==kind);if(source==null)return;
        double request=Math.Min(source.MassKg,kind==PossessionKind.CrushedCopperOre?1:.5),accepted=0;
        // Materialize natural/foreign inventory sources before changing the
        // scalar ledger; a failed physical pickup cannot create a charge.
        if(Inventory.Find(source.Id)==null&&!MovePossession(source.Id,PossessionPlace.Ground))return;
        source=Inventory.Find(source.Id);if(source==null)return;WitnessPropertyUse(source);
        if(kind==PossessionKind.Charcoal)accepted=CopperWorking.LoadCharcoal(s,request);
        else if(kind==PossessionKind.CopperMetal&&source.Copper!=null)accepted=CopperWorking.LoadMetal(s,request,CurrentWeather.TemperatureC);
        else if(kind==PossessionKind.CrushedCopperOre&&source.Copper!=null)accepted=CopperWorking.LoadOre(s,request,source.Copper.CopperKg*request/source.MassKg,source.Copper.Crushed,CurrentWeather.TemperatureC);
        else if(source.LaterMetal!=null)accepted=LaterMetallurgy.Load(s,source,request,CurrentWeather.TemperatureC);
        if(accepted<=0){InventoryFeedback("There is no room for that charge.");return;}
        double old=source.MassKg,left=Math.Max(0,old-accepted);
        if(left<.00001){Inventory.Items.Remove(source);RemoveDroppedBody(source.Id);}else{Foraging.Resize(source,left);if(source.Copper!=null)source.Copper.CopperKg*=left/old;if(source.LaterMetal!=null)source.LaterMetal.Scale(left/old);}
        RefreshChangedPossession(source);campUpdateAt=0;InventoryFeedback("Deposited "+accepted.ToString("0.###")+" kg into the finite charge.");
    }
    void CoverCopperCharge(CampObject c)
    {
        if(!CopperHave(p=>p.Kind==PossessionKind.RawClay,1)){InventoryFeedback("Bring one kilogram of clay to bank the covered charge.");return;}
        CopperWork(c,"Digging and banking a clay cover around the charge",300,()=>
        {if(CopperDepositMass(c,p=>p.Kind==PossessionKind.RawClay,1)){c.Copper.Covered=true;c.Copper.CharcoalCovered=true;InventoryFeedback("The charcoal-rich charge is covered; air can enter through the nozzle.");}});
    }
    void IgniteCopperCharge(CampObject c)
    {
        if(!CopperReach(c)||c.Copper==null)return;AdvanceCopperWorkshop(c);
        if(!CopperWorking.Ignite(c.Copper,CopperLiveIgnition(c))){InventoryFeedback("The charcoal charge needs real live flame or embers.");return;}
        InventoryFeedback("Charcoal catches. Sustained air is needed for reduction and melting.");campUpdateAt=0;
    }
    string CopperBlowReason(CampObject c,CopperProduct? product)
    {
        if(!CopperReach(c)||c.Copper==null||!c.Copper.Lined)return "Prepare a lined copper hearth first.";
        if(!c.Copper.Burning||c.Copper.CharcoalKg<=0)return "Ignite a real charcoal charge first.";
        if(!CopperCrafting.NozzleReady(CopperGear(c,PossessionKind.FiredTuyere)))return "Install a dry, fired clay nozzle.";
        if(CopperPipe()==null)return "Hold a real reed stem bundle to use as the blowpipe.";
        if(c.Copper.Later?.IronOreKg>0&&CopperPipe()?.Kind!=PossessionKind.LeatherBellows)return "Bring actual wood and leather bellows for the iron bloomery charge.";
        if(product.HasValue&&(!CopperCrafting.CrucibleReady(CopperGear(c,PossessionKind.FiredCrucible))||!CopperCrafting.MoldReady(CopperGear(c,PossessionKind.StoneCastingMold),product.Value)))return "Install a dry fired crucible and a dry stone mold with the matching cavity before the combined pour.";
        if(product.HasValue&&c.Copper.MoldCopperKg>0)return "Remove the previous casting first.";
        return "";
    }
    void BeginCopperBlowing(CampObject c,CopperProduct? pour=null,PossessionKind? forge=null)
    {
        string why=CopperBlowReason(c,pour);if(why.Length>0){InventoryFeedback(why);return;}
        AdvanceCopperWorkshop(c);var pipe=CopperPipe();if(Inventory.Find(pipe.Id)==null&&!MovePossession(pipe.Id,PossessionPlace.Ground))return;
        if(forge.HasValue){why=LaterForgeReason(c,forge.Value);if(why.Length>0){InventoryFeedback(why);return;}LaterMetallurgy.BeginForge(c.Copper,forge.Value);}
        double work=forge.HasValue?LaterMetallurgy.ForgeWork(forge.Value)+2400:3600;
        BeginWorldToolWork(pipe,forge.HasValue?"Working the bellows and hot forging "+PortableTechnology.Item(forge.Value)?.Name:pour.HasValue?"Blowing the charcoal charge and pouring "+(pour==CopperProduct.Awl?"an awl":"a flat axe head"):"Working the furnace air through the clay nozzle",work,()=>
        {
            AdvanceCopperWorkshop(c,true);if(pour.HasValue)PourCopper(c,pour.Value);
            if(forge.HasValue){var output=LaterMetallurgy.TakeForge(c.Copper,c.Position);if(output!=null)GiveCopperOutput(c,output);else InventoryFeedback("Continue the actual hot work: the charge needs enough reduced metal, heat and forging time.");}
            StopCopperCare(c);InventoryFeedback(pour.HasValue?"The blowing and pour attempt is complete; let the actual casting cool.":"Air work stopped; the finite fuel and charge retain their actual heat.");
        },()=>{AdvanceCopperWorkshop(c,true);StopCopperCare(c);});
        if(worldToolWork==null)return;copperCareCamp=c;copperCareWork=worldToolWork;copperCareProcessed=0;copperCareForgeKind=forge;c.Copper.AirRate=pipe.Kind==PossessionKind.LeatherBellows?.9:.8;c.Copper.AirUntilCampSeconds=Camp.SimulatedSeconds+.5;campMenu=null;CaptureMouse();
    }
    void StopCopperCare(CampObject c)
    {if(c?.Copper!=null)c.Copper.AirUntilCampSeconds=Camp.SimulatedSeconds;if(copperCareCamp==c){copperCareCamp=null;copperCareWork=null;copperCareProcessed=0;copperCareForgeKind=null;}}
    void PourCopper(CampObject c,CopperProduct product)
    {
        if(!CopperReach(c)||c.Copper==null)return;var mold=CopperGear(c,PossessionKind.StoneCastingMold);var crucible=CopperGear(c,PossessionKind.FiredCrucible);
        double request=product==CopperProduct.Awl?.05:.5;
        string why=CopperWorking.PourReason(c.Copper,mold?.Id,product,CopperCrafting.MoldReady(mold,product),CopperCrafting.CrucibleReady(crucible),request);
        double kg=CopperWorking.Pour(c.Copper,mold?.Id,product,CopperCrafting.MoldReady(mold,product),CopperCrafting.CrucibleReady(crucible),request);
        InventoryFeedback(kg>0?"Poured "+kg.ToString("0.###")+" kg into the actual stone mold. Let it cool.":why);campUpdateAt=0;RefreshCopperVisual(c,true);
    }
    void GiveCopperOutput(CampObject c,Possession output)
    {
        output.Position=c.Position;output.CaveSystemId=c.CaveSystemId;output.CaveFloorElevationM=c.CaveFloorElevationM;output.GroundOffsetM=.08;output.CampOwner=null;
        ReceiveToolMaterial(output);campUpdateAt=0;RefreshCopperVisual(c,true);
    }
    void TakeCopperCasting(CampObject c)
    {
        if(!CopperReach(c)||c.Copper==null)return;AdvanceCopperWorkshop(c);double temperature=c.Copper.MoldTemperatureC;
        double kg=CopperWorking.TakeCasting(c.Copper,out var product);if(kg>0)GiveCopperOutput(c,CopperCrafting.CreateCasting(product,kg,c.Position,temperature));else InventoryFeedback("Let the casting cool before taking it.");
    }
    void TakeCopperMetal(CampObject c)
    {
        if(!CopperReach(c)||c.Copper==null)return;AdvanceCopperWorkshop(c);double kg=CopperWorking.RecoverMetal(c.Copper,.05);
        if(kg>0)GiveCopperOutput(c,CopperCrafting.CreateMetal(kg,c.Position,c.Copper.TemperatureC));else InventoryFeedback("There is no cooled recoverable metal workpiece.");
    }
    string CopperCharcoalReason(CampObject c)
    {
        if(!CopperReach(c)||c.Copper==null||!c.Copper.Lined)return "Prepare a lined hearth first.";
        if(!c.Copper.CharcoalCovered)return "Bank a real clay cover with the digging stick first.";
        if(c.Copper.ThermalMassKg>1e-8||c.Copper.Burning||c.Copper.MoldCopperKg>0)return "Empty and cool the copper charge before making charcoal.";
        if(c.Copper.Charcoal!=null&&(c.Copper.Charcoal.WoodKg>1e-8||c.Copper.Charcoal.CharcoalProducedKg-c.Copper.Charcoal.CollectedKg>1e-8))return "Finish and collect the existing charcoal batch.";
        if(!CopperLiveIgnition(c))return "The covered wood needs actual live flame or embers to start.";
        if(!CopperHave(p=>WoodCrafting.Wood(p)&&p.WoodSoundness>.3,2))return "Bring at least two kilograms of real sound wood.";
        return CopperDigTool()==null?"Use a digging stick to bank the covered wood burn.":"";
    }
    void BeginCopperCharcoal(CampObject c)
    {
        string why=CopperCharcoalReason(c);if(why.Length>0){InventoryFeedback(why);return;}
        CopperWork(c,"Digging and banking a covered wood charcoal burn",600,()=>
        {
            if(CopperCharcoalReason(c).Length>0)return;
            var wood=CopperAvailable().Where(p=>WoodCrafting.Wood(p)&&p.WoodSoundness>.3).OrderByDescending(p=>p.MassKg).ToArray();
            double wanted=Math.Min(5,wood.Sum(p=>p.MassKg));if(wanted<2)return;
            var deposited=new List<Possession>();double total=0;
            foreach(var piece in wood){var part=CopperTakeMass(piece,Math.Min(wanted-total,piece.MassKg));if(part!=null){deposited.Add(part);total+=part.MassKg;}if(total>=wanted-1e-8)break;}
            if(total<2||!CopperWorking.StartCharcoal(c.Copper,total)){foreach(var part in deposited)GiveCopperOutput(c,part);return;}
            c.Copper.CharcoalLit=true;c.Copper.LastCampSeconds=Camp.SimulatedSeconds;InventoryFeedback("A real covered wood batch is lit. It takes six hot process hours, then cooling, to finish.");
        });
    }
    void TakeCopperCharcoal(CampObject c)
    {
        if(!CopperReach(c)||c.Copper?.Charcoal==null)return;AdvanceCopperWorkshop(c);double kg=CopperWorking.TakeCharcoal(c.Copper.Charcoal,5);
        if(kg<=0){InventoryFeedback("Finish and cool the charcoal batch first.");return;}
        var item=PortableTechnology.Create(PossessionKind.Charcoal,c.Position);Foraging.Resize(item,kg);GiveCopperOutput(c,item);
    }
    void AdvanceCopperCharcoal(CopperHearth s,double seconds,double ambient)
    {
        var batch=s.Charcoal;if(batch==null)return;
        double hot=0;
        if(s.CharcoalLit&&batch.WoodKg>1e-8)
        {
            double target=s.CharcoalCovered?450:650,warm=batch.TemperatureC>=300?0:-170*Math.Log((300-target)/(batch.TemperatureC-target));
            hot=Math.Min(seconds,Math.Max(0,warm)+Math.Max(0,21600-batch.ProcessSeconds));
            CopperWorking.AdvanceCharcoal(batch,hot,ambient,true,s.CharcoalCovered);
        }
        if(batch.WoodKg<=1e-8)s.CharcoalLit=false;
        if(seconds>hot)CopperWorking.AdvanceCharcoal(batch,seconds-hot,ambient,false,s.CharcoalCovered);
    }
    void AdvanceCopperWorkshop(CampObject c,bool finishCare=false)
    {
        var s=c?.Copper;if(s==null)return;double now=Camp.SimulatedSeconds;
        if(s.LastCampSeconds<0){s.LastCampSeconds=now;return;}
        double elapsed=Math.Max(0,Math.Min(1e12,now-s.LastCampSeconds));
        bool active=copperCareCamp==c&&copperCareWork!=null&&(worldToolWork==copperCareWork||finishCare)&&CopperReach(c)&&Ready&&
            (finishCare||!paused&&!mapOpen&&!ecologyOpen&&!chatOpen&&!DeathVisible);
        bool nozzle=CopperCrafting.NozzleReady(CopperGear(c,PossessionKind.FiredTuyere)),crucible=CopperCrafting.CrucibleReady(CopperGear(c,PossessionKind.FiredCrucible));
        double ambient=CurrentWeather.TemperatureC;
        if(active&&nozzle)
        {
            double nominal=Math.Min(copperCareWork.Required-copperCareProcessed,Math.Max(elapsed,Math.Max(0,Math.Min(copperCareWork.Done,copperCareWork.Required)-copperCareProcessed)));
            LaterMetallurgy.Advance(s,nominal,ambient,s.AirRate,s.Covered,crucible,true,copperCareForgeKind.HasValue&&LaterForgeTools());copperCareProcessed+=nominal;
            if(elapsed>nominal)LaterMetallurgy.Advance(s,elapsed-nominal,ambient,0,s.Covered,crucible,nozzle);
            s.AirUntilCampSeconds=now+.5;
        }
        else
        {
            bool smithWorking=NpcSmithAt(c)!=null;
            double air=Math.Min(elapsed,Math.Max(0,s.AirUntilCampSeconds-s.LastCampSeconds));
            if(air>0)LaterMetallurgy.Advance(s,air,ambient,s.AirRate,s.Covered,crucible,nozzle,smithWorking);
            if(elapsed>air)LaterMetallurgy.Advance(s,elapsed-air,ambient,0,s.Covered,crucible,nozzle);
        }
        AdvanceCopperCharcoal(s,elapsed,ambient);s.LastCampSeconds=now;
    }
    void CaptureCopperWorkshops()
    {
        foreach(var c in Camp.Objects)if(c.Copper!=null){AdvanceCopperWorkshop(c);c.Copper.AirUntilCampSeconds=Camp.SimulatedSeconds;}
    }
    void UpdateCopperWorkshops()
    {
        if(!Ready)return;if(copperCareCamp!=null)AdvanceCopperWorkshop(copperCareCamp);
        long started=System.Diagnostics.Stopwatch.GetTimestamp();int examined=0;
        while(Camp.Objects.Count>0&&examined++<64&&ElapsedHumanMs(started)<2)
        {
            if(copperSurveyCursor>=Camp.Objects.Count)copperSurveyCursor=0;var c=Camp.Objects[copperSurveyCursor++];if(c.Copper==null)continue;
            AdvanceCopperWorkshop(c);if(PlayerCampSpace(c)&&(c.Position-Position).Length*frame.RadiusM<250)RefreshCopperVisual(c);
        }
    }
    string CopperWorkshopPrompt(CampObject c)
    {var s=c?.Copper;return s==null?null:"Copper hearth - "+s.TemperatureC.ToString("0")+" C, "+(s.MoldCopperKg>0?"casting cooling":s.MetalKg>.00001?s.MetalKg.ToString("0.###")+" kg metal":"finite ore / charcoal charge")+"  [E quick action / Shift+E workshop]";}
    string CopperDismantleReason(CampObject c)
    {
        var s=c?.Copper;if(s==null)return "";
        if(s.Burning||s.CharcoalLit||Math.Max(s.TemperatureC,Math.Max(s.MoldTemperatureC,s.Charcoal?.TemperatureC??20))>80)return "Let the copper workshop and charcoal cool first.";
        if(s.ThermalMassKg>1e-8||s.MoldCopperKg>0||s.CharcoalKg>1e-8||s.Charcoal!=null&&(s.Charcoal.WoodKg>1e-8||s.Charcoal.CharcoalProducedKg-s.Charcoal.CollectedKg>1e-8))return "Recover the finite metal, casting and charcoal, then empty the residue.";
        return "";
    }
    double CopperContactDamagePerSecond(CampObject c,double distance)
        =>c?.Copper!=null&&distance<.55?Math.Max(0,(Math.Max(c.Copper.TemperatureC,c.Copper.MoldTemperatureC)-80)/150)*(1-distance/.55):0;
    void DrawCopperCampActions(CampObject c)
    {
        if(c?.Kind!=CampKind.Fire)return;
        void Button(string title,string reason,Action run){bool old=GUI.enabled;GUI.enabled=old&&reason.Length==0;if(GUILayout.Button(new GUIContent(title,reason),GUILayout.Height(30)))run();GUI.enabled=old;}
        if(c.Copper?.Lined!=true){Button("Line a copper workshop (2 kg clay + 3 kg stone)",CopperLineReason(c),()=>BeginCopperLining(c));return;}
        AdvanceCopperWorkshop(c);var s=c.Copper;GUILayout.Label("Copper workshop: "+s.TemperatureC.ToString("0")+" C | fuel "+s.CharcoalKg.ToString("0.##")+" kg | metal "+s.MetalKg.ToString("0.###")+" kg");
        GUILayout.Label("Unreduced copper "+s.OreCopperKg.ToString("0.###")+" kg | "+(s.Covered?"covered reducing charge":"open charge"));
        bool allowed=PlayerMayUseCamp(c);string permission=allowed?"":"Use your own workshop.";
        foreach(var kind in new[]{PossessionKind.FiredCrucible,PossessionKind.FiredTuyere,PossessionKind.StoneCastingMold})
        {
            var owned=CopperGear(c,kind);var available=CopperAvailable().FirstOrDefault(p=>p.Kind==kind);
            if(owned==null)Button("Install "+(PortableTechnology.Item(kind)?.Name??kind.ToString()),permission.Length>0?permission:available==null?"Bring the actual prepared gear.":"",()=>InstallCopperGear(c,available));
            else Button("Return "+owned.Name,permission.Length>0?permission:Math.Max(s.TemperatureC,s.MoldTemperatureC)>80||owned.Id==s.MoldId&&s.MoldCopperKg>0?"Let the charge cool and remove its casting first.":"",()=>ReturnCopperGear(c,owned));
        }
        foreach(var kind in new[]{PossessionKind.CrushedCopperOre,PossessionKind.CopperMetal,PossessionKind.Charcoal})
            Button("Deposit "+(PortableTechnology.Item(kind)?.Name??kind.ToString()),permission.Length>0?permission:!CopperAvailable().Any(p=>p.Kind==kind)?"Bring actual carried material.":"",()=>LoadCopperStock(c,kind));
        if(!s.Covered)Button("Bank the charge cover (1 kg clay)",permission,()=>CoverCopperCharge(c));
        Button("Ignite charcoal from real flame / embers",permission.Length>0?permission:s.CharcoalKg<=0?"Deposit real charcoal first.":!CopperLiveIgnition(c)?"Bring live fire or embers.":"",()=>IgniteCopperCharge(c));
        Button("Blow steadily through reed and nozzle",permission.Length>0?permission:CopperBlowReason(c,null),()=>BeginCopperBlowing(c));
        foreach(var product in new[]{CopperProduct.Awl,CopperProduct.FlatAxe})
            Button("Blow and pour "+(product==CopperProduct.Awl?"an awl":"a flat axe head"),permission.Length>0?permission:CopperBlowReason(c,product),()=>BeginCopperBlowing(c,product));
        var mold=CopperGear(c,PossessionKind.StoneCastingMold);var crucible=CopperGear(c,PossessionKind.FiredCrucible);
        foreach(var product in new[]{CopperProduct.Awl,CopperProduct.FlatAxe})
            Button("Pour molten copper: "+(product==CopperProduct.Awl?"awl":"flat axe head"),permission.Length>0?permission:CopperWorking.PourReason(s,mold?.Id,product,CopperCrafting.MoldReady(mold,product),CopperCrafting.CrucibleReady(crucible),product==CopperProduct.Awl?.05:.5),()=>PourCopper(c,product));
        Button("Take cooled casting",permission.Length>0?permission:s.MoldCopperKg<=0?"There is no casting.":s.MoldTemperatureC>80?"The casting is still hot.":"",()=>TakeCopperCasting(c));
        Button("Recover a cooled metal workpiece",permission.Length>0?permission:s.MetalKg<.00001?"No metal remains.":s.TemperatureC>80?"The charge is still hot.":"",()=>TakeCopperMetal(c));
        Button("Make a covered wood charcoal batch",permission.Length>0?permission:CopperCharcoalReason(c),()=>BeginCopperCharcoal(c));
        if(s.Charcoal!=null)GUILayout.Label("Charcoal batch: "+Math.Round(s.Charcoal.ProcessSeconds/21600*100)+"% | "+Math.Max(0,s.Charcoal.CharcoalProducedKg-s.Charcoal.CollectedKg).ToString("0.###")+" kg charcoal | "+s.Charcoal.TemperatureC.ToString("0")+" C");
        Button("Collect cooled bulk charcoal",permission.Length>0?permission:s.Charcoal==null||s.Charcoal.CharcoalProducedKg<=s.Charcoal.CollectedKg?"No produced charcoal remains.":s.Charcoal.TemperatureC>80?"The charcoal is still hot.":"",()=>TakeCopperCharcoal(c));
        Button("Empty cooled ore residue",permission.Length>0?permission:s.TemperatureC>80||s.MetalKg>=.001||s.MoldCopperKg>0?"Recover and cool the metal first.":"",()=>{if(CopperWorking.EmptyResidue(s)){InventoryFeedback("The spent residue is emptied; its copper loss stays recorded.");campUpdateAt=0;}});
        DrawLaterCampActions(c,allowed);
    }
    void RetireCopperScene(CopperScene scene)
    {
        if(scene?.Root==null)return;scene.Root.SetActive(false);
        foreach(var filter in scene.Root.GetComponentsInChildren<MeshFilter>(true))if(filter.sharedMesh!=null&&filter.sharedMesh.name.StartsWith("Camp ",StringComparison.Ordinal))Destroy(filter.sharedMesh);
        foreach(var child in scene.Root.GetComponentsInChildren<Transform>(true).Where(t=>inventoryCraftMeshes.ContainsKey(t.gameObject)||portableRoots.ContainsKey(t.gameObject)).ToArray())DestroyInventoryVisual(child.gameObject);
        Destroy(scene.Root);
    }
    void RefreshCopperVisual(CampObject c,bool force=false)
    {
        if(c.Copper==null||!campVisuals.TryGetValue(c.Id,out var camp)||camp.Root==null)return;
        int signature=c.Copper.Covered?31:17;foreach(var p in c.Copper.Gear)signature=unchecked(signature*31+p.Id.GetHashCode()+(int)p.Kind);
        signature=unchecked(signature*31+(int)(c.Copper.MoldCopperKg*10000));
        if(c.Copper.Later!=null)signature=unchecked(signature*31+(int)(c.Copper.Later.IronKg*20)+(c.Copper.TemperatureC>=700?256:0));
        if(copperScenes.TryGetValue(c.Id,out var old)&&!force&&old.Root!=null&&old.Parent==camp.Root&&old.Signature==signature)return;
        RetireCopperScene(old);
        var root=new GameObject("Owned copper workshop gear");root.layer=30;root.transform.SetParent(camp.Root.transform,false);int stone=0;
        if(c.Copper.Lined)
        {
            var lining=new GameObject("Owned clay lining",typeof(MeshFilter),typeof(MeshRenderer));lining.layer=30;lining.transform.SetParent(root.transform,false);
            lining.GetComponent<MeshFilter>().sharedMesh=LocalScatterMeshes.BuildCopperHearth(c.Copper.Covered);lining.GetComponent<MeshRenderer>().sharedMaterial=PortableMaterial();
        }
        foreach(var p in c.Copper.Gear)
        {
            if(p.Kind==PossessionKind.RawClay)continue;
            var part=CreatePossessionVisual(p,30);part.transform.SetParent(root.transform,false);
            if(p.Kind==PossessionKind.FiredCrucible)part.transform.localPosition=new Vector3(.02f,.08f,0);
            else if(p.Kind==PossessionKind.FiredTuyere){part.transform.localPosition=new Vector3(-.27f,.08f,0);part.transform.localRotation=Quaternion.Euler(0,0,80);}
            else if(p.Id.EndsWith("-smithy-anvil",StringComparison.Ordinal))part.transform.localPosition=new Vector3(0,.01f,.65f);
            else if(p.Kind==PossessionKind.LeatherBellows){part.transform.localPosition=new Vector3(-.5f,.06f,0);part.transform.localRotation=Quaternion.Euler(90,0,0);}
            else if(p.Kind==PossessionKind.StoneCastingMold)part.transform.localPosition=new Vector3(.55f,.01f,0);
            else{float angle=stone++*2.399963f;part.transform.localPosition=new Vector3(Mathf.Sin(angle)*.4f,.005f,Mathf.Cos(angle)*.4f);}
        }
        if(c.Copper.Later?.IronKg>.005)
        {
            // This is a view of the existing conserved iron charge, not a new
            // inventory item or a second source of recoverable metal.
            double kg=Math.Min(.8,c.Copper.Later.IronKg);var billet=LaterMetallurgy.Create(PossessionKind.IronBar,kg,c.Position,0,0,kg,c.Copper.TemperatureC);
            if(c.Copper.TemperatureC>=700)billet.Tint=new V(.95,.22,.055);
            var visual=CreatePossessionVisual(billet,30);visual.transform.SetParent(root.transform,false);var anvil=c.Copper.Gear.FirstOrDefault(p=>p.Id.EndsWith("-smithy-anvil",StringComparison.Ordinal));
            visual.transform.localPosition=anvil==null?new Vector3(0,.07f,0):new Vector3(0,(float)anvil.HeightM+.025f,.65f);visual.transform.localRotation=Quaternion.Euler(90,0,0);
        }
        if(c.Copper.MoldCopperKg>=CopperWorking.MinimumCastingKg(c.Copper.MoldProduct))
        {
            var casting=CopperCrafting.CreateCasting(c.Copper.MoldProduct,c.Copper.MoldCopperKg,c.Position,c.Copper.MoldTemperatureC);
            var visual=CreatePossessionVisual(casting,30);visual.transform.SetParent(root.transform,false);visual.transform.localPosition=new Vector3(.55f,.08f,0);visual.transform.localRotation=Quaternion.Euler(90,0,0);
        }
        copperScenes[c.Id]=new CopperScene{Root=root,Parent=camp.Root,Signature=signature};
    }
}
