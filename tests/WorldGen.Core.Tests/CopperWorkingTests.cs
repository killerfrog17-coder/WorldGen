using WorldGen.Core;
using WorldGen.Serialization;

static class CopperWorkingTests
{
    public static void Run(Action<bool,string> check)
    {
        var piece=new CopperPiece{CopperKg=.05};
        check(CopperWorking.ColdWork(piece,600)&&piece.Hardness>.45&&piece.CopperKg==.05,"Cold-working native copper hardens a finite metal piece without ore extraction.");
        var annealed=piece.Copy();var partition=piece.Copy();CopperWorking.Anneal(annealed,600,600);for(int i=0;i<6;i++)CopperWorking.Anneal(partition,100,600);
        check(annealed.Hardness<.02&&Math.Abs(annealed.Hardness-partition.Hardness)<1e-10&&Math.Abs(annealed.TemperatureC-partition.TemperatureC)<1e-8,"Hearth annealing restores workability with partition-independent thermal exposure.");
        CopperWorking.Anneal(annealed,600,20);check(CopperWorking.ColdWork(annealed,600)&&annealed.CopperKg==.05,"Cooled annealed copper can be worked again without metal creation.");
        var cracked=new CopperPiece{CopperKg=.05};check(!CopperWorking.ColdWork(cracked,1200)&&cracked.Cracked,"Excess cold work can crack copper rather than grant limitless free shaping.");CopperWorking.Anneal(cracked,600,600);
        check(cracked.Cracked&&cracked.CopperKg==.05,"Annealing cannot heal fractures or delete recoverable metal.");
        var orePiece=new CopperPiece{CopperKg=.1,Ore=true};check(!CopperWorking.ColdWork(orePiece,600),"Copper-bearing ore cannot be cold-forged into a tool.");
        var carbon=new CopperHearth();check(CopperWorking.StartCharcoal(carbon,4),"A charcoal batch starts from real finite dry wood.");
        var carbonParts=carbon.Charcoal.Copy();CopperWorking.AdvanceCharcoal(carbon.Charcoal,10800,20,true,true);for(int i=0;i<108;i++)CopperWorking.AdvanceCharcoal(carbonParts,100,20,true,true);
        check(carbon.Charcoal.CharcoalProducedKg>0&&carbon.Charcoal.CharcoalProducedKg<1&&Math.Abs(carbon.Charcoal.CharcoalProducedKg-carbonParts.CharcoalProducedKg)<1e-9,"Covered wood conversion has a finite quarter-mass yield and stable catch-up partition.");
        check(CopperWorking.TakeCharcoal(carbon.Charcoal,10)==0,"Hot charcoal cannot be collected as a cold portable batch.");
        CopperWorking.AdvanceCharcoal(carbon.Charcoal,3600,20,false,true);double charcoal=CopperWorking.TakeCharcoal(carbon.Charcoal,10);
        check(charcoal>0&&charcoal<=4*CopperWorking.CharcoalYield&&CopperWorking.TakeCharcoal(carbon.Charcoal,10)==0,"Collected charcoal debits its saved batch exactly once.");carbon.Validate();
        var complete=new CopperHearth();CopperWorking.StartCharcoal(complete,4);CopperWorking.AdvanceCharcoal(complete.Charcoal,30000,20,true,true);CopperWorking.AdvanceCharcoal(complete.Charcoal,3600,20,false,true);
        check(CopperWorking.TakeCharcoal(complete.Charcoal,10)==1&&complete.Charcoal.WoodKg==0&&CopperWorking.StartCharcoal(complete,2),"A completed finite charcoal batch empties and accepts a later real wood charge.");
        var open=new CopperHearth();CopperWorking.StartCharcoal(open,4);CopperWorking.AdvanceCharcoal(open.Charcoal,10800,20,true,false);open.Validate();
        check(open.Charcoal.CharcoalProducedKg==0&&open.Charcoal.VolatileLossKg>0,"Uncovered burning consumes wood without pretending it made bulk charcoal.");
        CopperHearth Charge(bool crushed=true)
        {
            var s=new CopperHearth();CopperWorking.LoadOre(s,1,.35,crushed);CopperWorking.LoadCharcoal(s,2);CopperWorking.Ignite(s,true);return s;
        }
        var raw=Charge(false);check(raw.ChargedCopperKg==0,"Uncrushed ore is rejected without silently debiting an ore charge.");
        var unfueled=new CopperHearth();CopperWorking.LoadOre(unfueled,1,.35,true);CopperWorking.Advance(unfueled,7200,20,.8,true,true,true);
        check(!CopperWorking.Ignite(unfueled,true)&&unfueled.MetalKg==0&&unfueled.OreCopperKg==.35,"A cold unfueled charge cannot smelt by elapsed time alone.");
        var noAir=Charge();CopperWorking.Advance(noAir,3600,20,.8,true,true,false);
        check(noAir.TemperatureC<850&&noAir.MetalKg==0,"Missing usable air delivery limits temperature and prevents ore reduction.");
        var oxidizing=Charge();CopperWorking.LoadMetal(oxidizing,.05);CopperWorking.Advance(oxidizing,3600,20,.8,false,true,true);oxidizing.Validate();
        check(oxidizing.OreCopperKg==.35&&oxidizing.MetalKg<.05&&oxidizing.LostCopperKg>0,"Hot oxidizing conditions do not reduce ore and can oxidize exposed metal.");
        var smelt=Charge();var split=smelt.Copy();CopperWorking.Advance(smelt,3600,20,.8,true,true,true);for(int i=0;i<36;i++)CopperWorking.Advance(split,100,20,.8,true,true,true);
        check(smelt.TemperatureC>=CopperWorking.MeltingC&&smelt.MetalKg>.2&&smelt.OreCopperKg<.1,"One properly fueled reducing charge can both extract and melt copper.");
        check(Math.Abs(smelt.MetalKg-split.MetalKg)<1e-8&&Math.Abs(smelt.TemperatureC-split.TemperatureC)<1e-8&&Math.Abs(smelt.CharcoalKg-split.CharcoalKg)<1e-8,"Charged hearth catch-up agrees with split processing intervals.");smelt.Validate();split.Validate();
        check(CopperWorking.Pour(smelt,"mold",CopperProduct.Awl,false,true,.05)==0&&CopperWorking.Pour(smelt,"mold",CopperProduct.Awl,true,false,.05)==0,"Pouring requires a dry mold and real usable crucible.");
        var cool=smelt.Copy();cool.TemperatureC=1083;check(CopperWorking.Pour(cool,"mold",CopperProduct.Awl,true,true,.05)==0,"Copper below1084C cannot be poured as molten metal.");
        double poured=CopperWorking.Pour(smelt,"mold",CopperProduct.Awl,true,true,.05);
        check(poured==.05&&CopperWorking.Pour(smelt,"mold",CopperProduct.Awl,true,true,.05)==0&&CopperWorking.TakeCasting(smelt,out _)==0,"A hot casting holds actual poured metal and blocks duplicate pours or hot recovery.");
        var saved=WorldJson.Read<CopperHearth>(WorldJson.Write(smelt));saved.Validate();
        check(saved.MoldId=="mold"&&saved.MoldCopperKg==poured&&saved.Copy().Charcoal==null,"Current JSON retains charged hearth and uncollected casting continuity.");
        saved.Burning=false;CopperWorking.Advance(saved,3600,20,0,true,true,true);double casting=CopperWorking.TakeCasting(saved,out var product);
        check(product==CopperProduct.Awl&&casting==.05&&CopperWorking.TakeCasting(saved,out _)==0,"A cooled casting can be recovered once after save/reload.");
        double recovered=CopperWorking.RecoverMetal(saved,10);saved.Validate();
        check(Math.Abs(saved.ChargedCopperKg-saved.OreCopperKg-saved.MetalKg-saved.MoldCopperKg-saved.RecoveredCopperKg-saved.LostCopperKg)<1e-8&&recovered+casting<=.35,"Actual ore copper remains closed across extraction, oxidation, pouring and recovery.");
        check(CopperWorking.RecoverMetal(saved,10)==0,"Repeated metal recovery cannot duplicate an emptied stock.");
        var fuel=new CopperHearth();check(CopperWorking.LoadCharcoal(fuel,10)==5&&CopperWorking.LoadCharcoal(fuel,1)==0,"Finite fuel capacity accepts only deposited mass.");
        CopperWorking.Ignite(fuel,true);CopperWorking.Advance(fuel,100000,20,.8,true,true,true);fuel.Validate();check(!fuel.Burning&&fuel.CharcoalKg<1e-10&&fuel.TemperatureC<21,"Fuel exhaustion cools the hearth without an immortal heat source.");
        var tiny=new CopperHearth();CopperWorking.LoadMetal(tiny,.01);tiny.TemperatureC=1200;
        check(CopperWorking.Pour(tiny,"mold",CopperProduct.FlatAxe,true,true,.01)==0,"Tiny copper prills cannot become full axe heads.");
        var position=new V(1,0,0);var cast=CopperCrafting.CreateCasting(CopperProduct.Awl,.025,position);CopperCrafting.ValidateItem(cast);
        check(cast.MassKg==.025&&cast.Copper.CopperKg==.025&&cast.WidthM<CopperCrafting.Items.Single(i=>i.Kind==PossessionKind.CopperAwl).Width,"Portable casting geometry and metal content scale from actual poured mass.");
        var metal=CopperCrafting.CreateMetal(.1,position);var offcut=CopperCrafting.SplitMetal(metal,.04);CopperCrafting.ValidateItem(metal);CopperCrafting.ValidateItem(offcut);
        check(Math.Abs(metal.MassKg+offcut.MassKg-.1)<1e-10&&Math.Abs(metal.Copper.CopperKg+offcut.Copper.CopperKg-.1)<1e-10,"Splitting a workpiece transfers real metal without duplicating inventory mass.");
        var stock=CopperCrafting.Capture(new[]{offcut});var awl=PortableTechnology.Create(PossessionKind.CopperAwl,position);CopperCrafting.Finish(awl,stock,CopperCrafting.AwlRecipe);CopperCrafting.ValidateItem(awl);
        check(awl.MassKg==.04&&awl.Copper.CopperKg==.04&&awl.Copper.Hardness>.45,"Cold-work recipe preserves native metal and actual work hardening.");
        var ore=PortableTechnology.Create(PossessionKind.CopperOre,position);var oreStock=CopperCrafting.Capture(new[]{ore});var crushed=PortableTechnology.Create(PossessionKind.CrushedCopperOre,position);CopperCrafting.Finish(crushed,oreStock,CopperCrafting.CrushOreRecipe);CopperCrafting.ValidateItem(crushed);
        check(crushed.Copper.Crushed&&crushed.Copper.CopperKg==ore.Copper.CopperKg&&crushed.MassKg==ore.MassKg,"Ore crushing preserves actual contained copper and gangue rather than summoning metal.");
        var green=PortableTechnology.Create(PossessionKind.UnfiredCrucible,position);CopperCrafting.FireGear(green,CopperCrafting.FiringSeconds);
        check(green.Kind==PossessionKind.UnfiredCrucible,"Wet tempered gear cannot skip its drying stage.");CopperCrafting.DryGear(green,CopperCrafting.DrySeconds,0,0);CopperCrafting.FireGear(green,CopperCrafting.FiringSeconds);CopperCrafting.ValidateItem(green);
        check(CopperCrafting.CrucibleReady(green)&&!CopperCrafting.CrucibleReady(PortableTechnology.Create(PossessionKind.FiredClayPot,position)),"Only specifically prepared fired tempered gear counts as a copper crucible.");
        var mold=PortableTechnology.Create(PossessionKind.StoneCastingMold,position);check(!CopperCrafting.MoldReady(mold),"A newly worked stone mold must dry before use.");CopperCrafting.DryGear(mold,CopperCrafting.MoldDrySeconds,0,0);check(CopperCrafting.MoldReady(mold),"A dried prepared stone mold is usable.");
        check(mold.CopperMoldShape==CopperProduct.FlatAxe&&CopperCrafting.MoldReady(mold,CopperProduct.FlatAxe)&&!CopperCrafting.MoldReady(mold,CopperProduct.Awl),"A factory stone mold has a prepared flat-axe cavity and cannot cast an awl.");
        foreach(var shape in new[]{CopperProduct.FlatAxe,CopperProduct.Awl})
        {
            var recipe=PortableCrafting.Recipe(shape==CopperProduct.Awl?CopperCrafting.AwlMoldRecipe:CopperCrafting.MoldRecipe);
            var stone=new Possession{Id="mold-stock-"+shape,Kind=PossessionKind.LargeRock,MassKg=3,WidthM=.28,HeightM=.09,DepthM=.18,Variant=ToolStone.Encode(ToolStoneMaterial.Sandstone,0),Position=position};
            var hammer=new Possession{Id="mold-hammer-"+shape,Kind=PossessionKind.SmallRock,MassKg=.6,WidthM=.09,HeightM=.09,DepthM=.08,Variant=ToolStone.Encode(ToolStoneMaterial.FineBasalt,0),Position=position};
            var inventory=new PlayerInventory{Items={stone,hammer}};
            check(PortableCrafting.Plan(inventory,inventory.Items,recipe,stone.Id,out var plan,out _),"Actual suitable raw stone and a reusable hammer admit timed "+shape+" mold preparation.");
            var job=PortableCrafting.Start(inventory,plan);StoneCrafting.Advance(inventory,job,.05,new PlaySettings());
            check(job.Fraction>0&&job.Fraction<1&&stone.Kind==PossessionKind.LargeRock,"The "+shape+" cavity requires real unfinished pecking work.");
            var prepared=StoneCrafting.Advance(inventory,job,100000,new PlaySettings());inventory.Validate();
            check(prepared.Kind==PossessionKind.StoneCastingMold&&prepared.CopperMoldShape==shape&&!prepared.Dried&&inventory.Find(hammer.Id)==hammer&&prepared.MassKg<3,"Timed "+shape+" mold preparation consumes actual stone work and retains its reusable hammer.");
            CopperCrafting.DryGear(prepared,CopperCrafting.MoldDrySeconds,0,0);
            var restored=WorldJson.Read<Possession>(WorldJson.Write(prepared));CopperCrafting.ValidateItem(restored);
            check(CopperCrafting.MoldReady(restored,shape)&&!CopperCrafting.MoldReady(restored,shape==CopperProduct.Awl?CopperProduct.FlatAxe:CopperProduct.Awl)&&restored.Copy().CopperMoldShape==shape,"Copy/save retain the prepared "+shape+" cavity and reject the other casting shape.");
            check(!PortableCrafting.Plan(inventory,inventory.Items,PortableCrafting.Recipe(CopperCrafting.AwlMoldRecipe),prepared.Id,out _,out _)&&!PortableCrafting.Plan(inventory,inventory.Items,PortableCrafting.Recipe(CopperCrafting.MoldRecipe),prepared.Id,out _,out _),"A prepared cavity cannot be switched into another shape by reusing either raw-stone recipe.");
        }
        var invalidMold=mold.Copy();invalidMold.CopperMoldShape=(CopperProduct)99;try{CopperCrafting.ValidateItem(invalidMold);check(false,"Invalid mold shape must reject.");}catch(ArgumentException){check(true,"Save validation rejects an undefined prepared mold shape.");}
        var clay=PortableTechnology.Create(PossessionKind.RawClay,position);var temper=PortableTechnology.Create(PossessionKind.StoneTemper,position);temper.MassKg=.01;
        check(CopperCrafting.RecipeReason(clay,new[]{clay,temper},CopperCrafting.CrucibleRecipe).Length>0,"A token pinch of temper cannot back a full refractory-clay batch.");
        var limestone=new Possession{Kind=PossessionKind.LargeRock,Variant=ToolStone.Encode(ToolStoneMaterial.Limestone,0)};
        check(CopperCrafting.RecipeReason(limestone,new[]{limestone},CopperCrafting.MoldRecipe).Length>0,"Mold making checks actual rock rather than any arbitrary inventory stone.");
        var malformed=saved.Copy();malformed.RecoveredCopperKg+=1;try{malformed.Validate();check(false,"Broken copper ledger must reject.");}catch(ArgumentException){check(true,"Save validation rejects manufactured copper mass.");}
        var oreSource=new ScatterInstance{Id=651,Kind=ScatterKind.Stone,Variant=ToolStone.Encode(ToolStoneMaterial.Limestone,2)+300,WidthM=.13,HeightM=.1,Position=position,Color=new V(.6,.55,.4)};
        var occurrence=CopperOccurrences.Describe(oreSource);var collected=CopperOccurrences.Create(oreSource);CopperCrafting.ValidateItem(collected);
        check(collected.NaturalId==oreSource.Id&&collected.MassKg==occurrence.BodyKg&&collected.Copper.CopperKg==occurrence.CopperKg&&occurrence.Grade<=.30,"One loose ore source retains actual body mass, copper grade and collected identity.");
        var nativeSource=oreSource;nativeSource.Variant=ToolStone.Encode(ToolStoneMaterial.FineBasalt,1)+600;
        var nativePiece=CopperOccurrences.Create(nativeSource);CopperCrafting.ValidateItem(nativePiece);
        check(nativePiece.MassKg==nativePiece.Copper.CopperKg&&nativePiece.MassKg<=.25&&nativePiece.MassKg<CopperOccurrences.BodyMassKg(nativeSource),"Recovering native copper yields only the finite free-metal fragment, not the discarded host mass.");
        check(ToolStone.Material(oreSource.Variant)==ToolStoneMaterial.Limestone&&ToolStone.Material(nativeSource.Variant)==ToolStoneMaterial.FineBasalt,"Mineral occurrence markers retain their actual host material and shape encoding.");
        check(CopperOccurrences.Create(new ScatterInstance{Id=77,Kind=ScatterKind.Stone,Variant=ToolStone.Encode(ToolStoneMaterial.Granite,0),WidthM=.1,HeightM=.1})==null,"Ordinary loose stone does not become copper merely through collection.");
        var kiln=new CampObject{Kind=CampKind.Fire,Burning=true};CampRules.Add(kiln,new Possession{Id="copper-kiln-fuel",Kind=PossessionKind.TrimmedPole,MassKg=40,HeightM=.4,WidthM=.05});
        var kilnGear=PortableTechnology.Create(PossessionKind.UnfiredTuyere,position);CopperCrafting.DryGear(kilnGear,CopperCrafting.DrySeconds,0,0);kiln.CookingItems.Add(kilnGear);
        CampRules.Advance(kiln,CopperCrafting.FiringSeconds,0,0,0,0);
        check(kilnGear.Kind==PossessionKind.FiredTuyere&&CopperCrafting.NozzleReady(kilnGear),"The ordinary fueled camp firing route produces actual prepared copper-working equipment.");
        var nonfinite=new CopperPiece{CopperKg=.1,Hardness=double.NaN};try{nonfinite.Validate(.1);check(false,"Nonfinite work state must reject.");}catch(ArgumentException){check(true,"Save validation rejects nonfinite work state.");}
        var carbonSaved=WorldJson.Read<CopperHearth>(WorldJson.Write(carbon));carbonSaved.Validate();check(carbonSaved.Copy().Charcoal!=carbonSaved.Charcoal,"Saved charcoal batches deep-copy their finite remaining stock.");
    }
}
