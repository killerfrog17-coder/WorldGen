using System;
using System.Linq;
using UnityEngine;
using WorldGen.Core;

public sealed partial class LocalTerrainExplorer
{
    void TransferLaterCopper(CampObject camp)
    {if(!CopperReach(camp)||!PlayerMayUseCamp(camp))return;AdvanceCopperWorkshop(camp);double moved=LaterMetallurgy.TransferCopper(camp.Copper,.5);InventoryFeedback("Transferred "+moved.ToString("0.###")+" kg of actual copper to the alloy charge.");}
    void TakeLaterMetal(CampObject camp,PossessionKind kind)
    {if(!CopperReach(camp)||!PlayerMayUseCamp(camp))return;AdvanceCopperWorkshop(camp);var item=LaterMetallurgy.Recover(camp.Copper,kind,camp.Position);if(item!=null)GiveCopperOutput(camp,item);else InventoryFeedback("No cooled recoverable quantity of this metal remains.");}
    void CastLaterMetal(CampObject camp,PossessionKind kind)
    {if(!CopperReach(camp)||!PlayerMayUseCamp(camp))return;AdvanceCopperWorkshop(camp);var item=LaterMetallurgy.Cast(camp.Copper,kind,CopperGear(camp,PossessionKind.StoneCastingMold),CopperGear(camp,PossessionKind.FiredCrucible),camp.Position);if(item!=null)GiveCopperOutput(camp,item);}
    bool LaterForgeTools()
    {
        var goods=CopperAvailable();return goods.Any(p=>(PortableTechnology.Capabilities(p)&CraftCapability.Strike)!=0&&p.MassKg>=.3)&&goods.Any(p=>(PortableTechnology.Capabilities(p)&CraftCapability.Tongs)!=0);
    }
    string LaterForgeReason(CampObject camp,PossessionKind kind)
    {
        string why=CopperBlowReason(camp,null);if(why.Length>0)return why;
        if(CopperPipe()?.Kind!=PossessionKind.LeatherBellows)return "Bring actual wood and leather bellows for bloomery heat and smithing.";
        if(!LaterForgeTools())return "Bring a real hammering stone or hammer and usable wooden or iron tongs.";
        if(!camp.Copper.Covered)return "Bank the charcoal-rich reducing charge first.";
        return LaterMetallurgy.ForgeReason(camp.Copper,kind);
    }
    void DrawLaterCampActions(CampObject camp,bool allowed)
    {
        var hearth=camp.Copper;
        void Button(string title,string reason,Action run){bool old=GUI.enabled;GUI.enabled=old&&allowed&&reason.Length==0;if(GUILayout.Button(new GUIContent(title,reason),GUILayout.Height(30)))run();GUI.enabled=old;}
        GUILayout.Space(8);GUILayout.Label("Bronze and iron working: real ore, alloy and solid-state forging");
        foreach(var kind in new[]{PossessionKind.CrushedTinOre,PossessionKind.TinMetal,PossessionKind.IronOre,PossessionKind.RoastedIronOre,PossessionKind.IronBloom,PossessionKind.IronBar,PossessionKind.SteelBar,PossessionKind.BronzeMetal})
            Button("Deposit "+PortableTechnology.Item(kind).Name,CopperAvailable().Any(p=>p.Kind==kind)?"":"Bring the actual stock.",()=>LoadCopperStock(camp,kind));
        Button("Transfer cooled copper into the alloy crucible",hearth.TemperatureC>80?"Cool the copper first.":hearth.MetalKg<=0?"Load or reduce actual copper first.":"",()=>TransferLaterCopper(camp));
        var later=hearth.Later;if(later==null)return;
        GUILayout.Label("Charge Cu "+later.CopperKg.ToString("0.###")+" kg | Sn "+later.TinKg.ToString("0.###")+" kg | solid Fe "+later.IronKg.ToString("0.###")+" kg");
        GUILayout.Label("Unreduced tin "+later.TinOreKg.ToString("0.###")+" kg | iron "+later.IronOreKg.ToString("0.###")+" kg | hot forging "+later.ForgeSeconds.ToString("0")+" s");
        foreach(var kind in new[]{PossessionKind.BronzeMetal,PossessionKind.TinMetal,PossessionKind.IronBloom})
            Button("Recover cooled "+PortableTechnology.Item(kind).Name,hearth.TemperatureC>80?"Let the charge cool first.":"",()=>TakeLaterMetal(camp,kind));
        var mold=CopperGear(camp,PossessionKind.StoneCastingMold);var crucible=CopperGear(camp,PossessionKind.FiredCrucible);
        foreach(var kind in new[]{PossessionKind.BronzeMetal,PossessionKind.BronzeAxeHead,PossessionKind.BronzeSword})
            Button("Cast "+PortableTechnology.Item(kind).Name,LaterMetallurgy.CastReason(hearth,kind,mold,crucible),()=>CastLaterMetal(camp,kind));
        foreach(var kind in new[]{PossessionKind.IronBar,PossessionKind.SteelBar,PossessionKind.IronHammer,PossessionKind.IronTongs,PossessionKind.IronSaw,PossessionKind.IronNails,PossessionKind.IronAxeHead,PossessionKind.IronSword,PossessionKind.SteelSword,PossessionKind.MetalHelmet,PossessionKind.MailShirt})
            Button("Heat and forge "+PortableTechnology.Item(kind).Name,LaterForgeReason(camp,kind),()=>BeginCopperBlowing(camp,null,kind));
        Button("Empty cooled later-metal slag",hearth.TemperatureC>80?"Cool the charge first.":later.CopperKg+later.TinKg+later.IronKg>=.005?"Recover the remaining actual metal first.":"",()=>{if(LaterMetallurgy.EmptyResidue(hearth))InventoryFeedback("Slag is cleared; all element losses remain recorded.");});
    }
}
