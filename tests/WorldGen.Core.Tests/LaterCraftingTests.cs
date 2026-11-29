using WorldGen.Core;
using WorldGen.Serialization;

static class LaterCraftingTests
{
    public static void Run()
    {
        int count=0;void Check(bool value,string why){count++;if(!value)throw new Exception(why);}
        bool Near(double a,double b)=>Math.Abs(a-b)<1e-8;
        var position=new V(1,0,0);
        CopperHearth Hearth()=>new CopperHearth{Lined=true,Covered=true};
        var ore=PortableTechnology.Create(PossessionKind.IronOre,position);Foraging.Resize(ore,4);ore.LaterMetal.IronKg=1.8;
        var unfueled=Hearth();Check(LaterMetallurgy.Load(unfueled,ore,4)==4,"A later charge contains the actual accepted ore body and contained iron.");
        LaterMetallurgy.Advance(unfueled,7200,20,.9,true,true,true);
        Check(unfueled.Later.IronKg==0&&unfueled.Later.IronOreKg==1.8,"Elapsed time without finite charcoal cannot reduce iron.");
        var noAir=unfueled.Copy();CopperWorking.LoadCharcoal(noAir,3);CopperWorking.Ignite(noAir,true);LaterMetallurgy.Advance(noAir,7200,20,.9,true,true,false);
        Check(noAir.Later.IronKg==0&&noAir.TemperatureC<1100,"A missing fired air path cannot acquire bloomery heat.");
        var iron=unfueled.Copy();CopperWorking.LoadCharcoal(iron,3);CopperWorking.Ignite(iron,true);var split=iron.Copy();
        LaterMetallurgy.Advance(iron,7200,20,.9,true,true,true);for(int i=0;i<72;i++)LaterMetallurgy.Advance(split,100,20,.9,true,true,true);
        iron.Validate();split.Validate();
        Check(iron.Later.IronKg>.8&&iron.TemperatureC>=1100&&iron.TemperatureC<1538&&iron.CharcoalBurnedKg>0,"A real forced-air reducing charcoal charge produces solid iron below its melting temperature.");
        Check(Near(iron.Later.IronKg,split.Later.IronKg)&&Near(iron.TemperatureC,split.TemperatureC)&&Near(iron.CharcoalKg,split.CharcoalKg),"Bloomery threshold exposure and finite fuel agree across catch-up intervals.");
        LaterMetallurgy.BeginForge(iron,PossessionKind.IronBar);
        Check(LaterMetallurgy.TakeForge(iron,position)==null,"A reduced bloom cannot become a forged bar without actual hot hammer work.");
        CopperWorking.LoadCharcoal(iron,3);CopperWorking.Ignite(iron,true);LaterMetallurgy.Advance(iron,3600,20,.9,true,true,true,true);
        var bar=LaterMetallurgy.TakeForge(iron,position);iron.Validate();LaterCrafting.ValidateItem(bar);
        Check(bar?.Kind==PossessionKind.IronBar&&Near(bar.MassKg,.8)&&Near(bar.LaterMetal.IronKg,.8)&&bar.LaterMetal.TemperatureC>=700,"Hot forging recovers an actual finite mass of consolidated iron.");
        Check(LaterMetallurgy.TakeForge(iron,position)==null,"Recovering a forging consumes its charge and completed work once.");
        var beforeSteel=bar.Copy();var steelCharge=Hearth();LaterMetallurgy.Load(steelCharge,beforeSteel,.8);LaterMetallurgy.BeginForge(steelCharge,PossessionKind.SteelBar);
        Check(LaterMetallurgy.TakeForge(steelCharge,position)==null,"Cold iron is not relabelled as carburized steel by choosing an output.");
        var bronze=Hearth();CopperWorking.LoadMetal(bronze,1);Check(LaterMetallurgy.TransferCopper(bronze,1)==1&&bronze.MetalKg==0,"An alloy charge transfers existing actual copper without duplicating its original charge.");
        var tin=LaterMetallurgy.Create(PossessionKind.TinMetal,.2,position,0,.2,0);LaterMetallurgy.Load(bronze,tin,.2);
        CopperWorking.LoadCharcoal(bronze,3);CopperWorking.Ignite(bronze,true);LaterMetallurgy.Advance(bronze,3600,20,.9,true,true,true);
        var mold=PortableTechnology.Create(PossessionKind.StoneCastingMold,position);mold.CopperMoldShape=CopperProduct.Sword;mold.Dried=true;
        var crucible=PortableTechnology.Create(PossessionKind.FiredCrucible,position);crucible.Dried=true;
        var tooCold=bronze.Copy();tooCold.TemperatureC=1083;
        Check(LaterMetallurgy.Cast(tooCold,PossessionKind.BronzeSword,mold,crucible,position)==null,"Unmolten copper and tin cannot produce a bronze casting.");
        var sword=LaterMetallurgy.Cast(bronze,PossessionKind.BronzeSword,mold,crucible,position);bronze.Validate();LaterCrafting.ValidateItem(sword);
        Check(sword?.Kind==PossessionKind.BronzeSword&&Near(sword.MassKg,sword.LaterMetal.CopperKg+sword.LaterMetal.TinKg)&&Near(bronze.Later.CopperKg+sword.LaterMetal.CopperKg,1)&&Near(bronze.Later.TinKg+sword.LaterMetal.TinKg,.2),"Bronze casting conserves both actual alloying metals and the output's real mass.");
        Check(LaterMetallurgy.Cast(bronze,PossessionKind.BronzeSword,mold,crucible,position)==null,"An exhausted casting charge cannot repeat a full-size sword.");
        LaterMetallurgy.Advance(bronze,40000,20,0,true,true,true);
        var remnant=LaterMetallurgy.Recover(bronze,PossessionKind.BronzeMetal,position);bronze.Validate();
        Check(remnant!=null&&remnant.MassKg<.25&&Near(remnant.MassKg,remnant.LaterMetal.CopperKg+remnant.LaterMetal.TinKg)&&LaterMetallurgy.EmptyResidue(bronze)&&bronze.Later.StoredMassKg<1e-8,"A cooled small residual alloy retains both metals and permits finite workshop reuse.");
        var restored=WorldJson.Read<CopperHearth>(WorldJson.Write(bronze));restored.Validate();
        Check(Near(restored.Later.CopperKg,bronze.Later.CopperKg)&&restored.Copy().Later!=restored.Later,"Save/load and copies preserve finite later charges independently.");
        var rawTin=PortableTechnology.Create(PossessionKind.TinOre,position);
        Check(LaterMetallurgy.Load(Hearth(),rawTin,rawTin.MassKg)==0,"Unprepared cassiterite is not silently accepted as crushed ore.");
        var yarnRecipe=PortableCrafting.Recipe("later-spin-plant");var fibre=PortableTechnology.Create(PossessionKind.PreparedFibre,position);var inventory=new PlayerInventory{Items={fibre}};
        Check(!PortableCrafting.Plan(inventory,inventory.Items,yarnRecipe,fibre.Id,out _,out _),"Yarn production needs an actual reusable spindle.");
        var spindle=PortableTechnology.Create(PossessionKind.Spindle,position);inventory.Items.Add(spindle);double fibreMass=fibre.MassKg;
        Check(PortableCrafting.Plan(inventory,inventory.Items,yarnRecipe,fibre.Id,out var yarnPlan,out _),"A spindle and prepared real fibres admit timed spinning.");
        var yarn=PortableCrafting.Advance(inventory,PortableCrafting.Start(inventory,yarnPlan),100000,new PlaySettings());inventory.Validate();
        Check(yarn.Kind==PossessionKind.PlantYarn&&Near(yarn.MassKg,fibreMass*yarnRecipe.Yield)&&inventory.Find(spindle.Id)==spindle,"Spinning retains only finite fibre yield and keeps its reusable spindle.");
        var loom=PortableTechnology.Create(PossessionKind.Loom,position);var clothInventory=new PlayerInventory{Items={loom}};for(int i=0;i<4;i++)clothInventory.Items.Add(PortableTechnology.Create(PossessionKind.PlantYarn,position));
        var clothRecipe=PortableCrafting.Recipe("later-weave-linen");var first=clothInventory.Items.First(p=>p.Kind==PossessionKind.PlantYarn);double yarnMass=clothInventory.Items.Where(p=>p.Kind==PossessionKind.PlantYarn).Sum(p=>p.MassKg);
        Check(PortableCrafting.Plan(clothInventory,clothInventory.Items,clothRecipe,first.Id,out var clothPlan,out _),"Four actual yarn portions and a loom admit cloth weaving.");
        var cloth=PortableCrafting.Advance(clothInventory,PortableCrafting.Start(clothInventory,clothPlan),100000,new PlaySettings());clothInventory.Validate();
        Check(cloth.Kind==PossessionKind.LinenCloth&&Near(cloth.MassKg,yarnMass*clothRecipe.Yield)&&clothInventory.Items.Count==2,"Weaving consumes real yarn once and preserves the reusable loom.");
        var shieldRecipe=PortableCrafting.Recipe("later-shield");Check(shieldRecipe.Materials.Any(n=>n.Kinds.Contains(PossessionKind.IronBar)&&n.Kinds.Contains(PossessionKind.BronzeMetal)),"The shield's visible metal boss requires actual metal stock.");
        var shield=PortableTechnology.Create(PossessionKind.WoodenShield,position);LaterCrafting.ValidateItem(shield);
        Check(shield.LaterMetal.IronKg>0&&ItemUseRules.Profile(shield).BlockFraction>.8&&ItemUseRules.Profile(sword).Weapon,"Actual shields and swords participate in existing combat behavior.");
        var rock=new ScatterInstance{Id=987,Kind=ScatterKind.Stone,Variant=ToolStone.Encode(ToolStoneMaterial.Granite,1)+399,WidthM=.15,HeightM=.1,Position=position};
        var collected=CopperOccurrences.Create(rock);LaterCrafting.ValidateItem(collected);
        Check(collected.Kind==PossessionKind.TinOre&&collected.NaturalId==rock.Id&&collected.LaterMetal.TinKg<collected.MassKg&&CopperOccurrences.HostVariant(rock.Variant)==ToolStone.Encode(ToolStoneMaterial.Granite,1),"Natural later ore retains one finite rock identity, body and grade with its original host shape.");
        Console.WriteLine("PASS "+count+" later crafting and finite metallurgy checks");
    }
}
