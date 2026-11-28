using System;
using System.Linq;
using WorldGen.Core;
using WorldGen.Serialization;

static class MesolithicCraftingTests
{
    public static void Run()
    {
        int checks=0;void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message);}
        var settings=new PlaySettings();var at=new V(1,0,0);
        Possession Make(PossessionKind kind)=>PortableTechnology.Create(kind,at);
        var state=new PlayerInventory();
        var striker=new Possession{Id="striker",Kind=PossessionKind.SmallRock,Position=at,WidthM=.1,HeightM=.08,DepthM=.09,MassKg=.4,Variant=ToolStone.Encode(ToolStoneMaterial.Granite,0)};
        var cutter=Make(PossessionKind.HaftedKnife);state.Items.AddRange(new[]{striker,cutter});
        Possession Complete(string recipe,Possession primary)
        {
            double before=state.Items.Sum(i=>i.MassKg);
            Check(PortableCrafting.Plan(state,state.Items,PortableCrafting.Recipe(recipe),primary.Id,out var plan,out string reason),recipe+": "+reason);
            var tools=plan.Tools.ToArray();var consumed=plan.Ingredients.Skip(1).ToArray();
            var job=PortableCrafting.Start(state,plan);var output=StoneCrafting.Advance(state,job,10000,settings);
            Check(output!=null&&output.Id==primary.Id,"Craft retains physical primary identity: "+recipe);
            Check(state.Items.Sum(i=>i.MassKg)<=before+1e-12,"Craft cannot create material mass: "+recipe);
            Check(tools.All(id=>state.Find(id)!=null)&&consumed.All(id=>state.Find(id)==null),"Exact ingredient consumption and reusable tools: "+recipe);
            state.Validate();return output;
        }
        Possession Bladelet()
        {
            var flake=new Possession{Id=Guid.NewGuid().ToString("N"),Kind=PossessionKind.StoneFlake,Position=at,WidthM=.07,HeightM=.008,DepthM=.05,MassKg=.02,EdgeSharpness=.9,Variant=ToolStone.Encode(ToolStoneMaterial.Quartzite,1)};
            state.Items.Add(flake);var output=Complete(MesolithicCrafting.BladeletRecipe,flake);
            Check(output.Kind==PossessionKind.Microlith&&output.MassKg<=.003&&ToolStone.Material(output.Variant)==ToolStoneMaterial.Quartzite,"Bladelet shaped from actual local stone");
            Check((PortableTechnology.Capabilities(output)&CraftCapability.Cut)!=0,"Bare bladelet is a usable cutting tool");return output;
        }
        var unusable=new Possession{Id="bad-flake",Kind=PossessionKind.StoneFlake,Position=at,MassKg=.02,Variant=ToolStone.Encode(ToolStoneMaterial.Granite,0)};state.Items.Add(unusable);
        Check(!PortableCrafting.Plan(state,state.Items,PortableCrafting.Recipe(MesolithicCrafting.BladeletRecipe),unusable.Id,out _,out _),"Cannot make bladelets from unsuitable stone");state.Items.Remove(unusable);
        var bone=Make(PossessionKind.BonePoint);bone.MaterialOrigins=new(){new MaterialOrigin{Species="red-deer",AnimalId=731}};state.Items.Add(bone);
        var first=Bladelet();first.EdgeSharpness=.52;first.UseDamage=.24;var second=Bladelet();
        var pointRecipe=PortableCrafting.Recipe(MesolithicCrafting.PointRecipe);
        Check(!PortableCrafting.Plan(state,state.Items,pointRecipe,bone.Id,out _,out _),"Insets require real securing material");
        var glue=Make(PossessionKind.CompoundAdhesive);state.Items.Add(glue);
        Check(PortableCrafting.Plan(state,state.Items,pointRecipe,bone.Id,out var pointPlan,out _),"Prepared adhesive can secure the inset point");
        var partial=PortableCrafting.Start(state,pointPlan);StoneCrafting.Advance(state,partial,.05,settings);
        Check(partial.Fraction>0&&partial.Fraction<1,"Inset work has visible timed progress");
        state=WorldJson.Read<PlayerInventory>(WorldJson.Write(state));state.Validate();
        bone=state.Find(bone.Id);first=state.Find(first.Id);second=state.Find(second.Id);glue=state.Find(glue.Id);partial=state.Crafts.Single();
        double beforeProgress=partial.WorkSeconds;state.Items.Remove(second);
        Check(StoneCrafting.Advance(state,partial,10000,settings)==null&&!partial.Running&&partial.WorkSeconds==beforeProgress&&bone.Kind==PossessionKind.BonePoint,"Missing reserved bladelet pauses without consuming or converting");
        state.Items.Add(second);partial.Running=true;var point=StoneCrafting.Advance(state,partial,10000,settings);
        Check(point.Kind==PossessionKind.CompositePoint&&state.Find(first.Id)==null&&state.Find(second.Id)==null&&state.Find(glue.Id)==null,"Two insets and prepared adhesive are consumed");
        Check(point.HaftBonded&&Math.Abs(point.EdgeSharpness-.52)<1e-9&&Math.Abs(point.UseDamage-.24)<1e-9,"Composite retains adhesive and weakest inset condition");
        Check(ToolStone.Material(point.Variant)==ToolStoneMaterial.Quartzite&&point.MaterialOrigins.Any(o=>o.Species=="red-deer"&&o.AnimalId==731),"Stone material and bone provenance survive assembly and save/resume");
        var shaft=Make(PossessionKind.NotchedShaft);state.Items.Add(shaft);state.Items.Add(Make(PossessionKind.Cordage));state.Items.Add(Make(PossessionKind.SinewCord));
        var spear=Complete("bone-spear",shaft);
        Check(spear.Kind==PossessionKind.BoneTippedSpear&&state.Find(point.Id)==null&&spear.HaftBonded&&Math.Abs(spear.UseDamage-.24)<1e-9,"Inset point makes existing functional spear with its condition retained");
        Check(spear.MaterialOrigins.Any(o=>o.AnimalId==731)&&ToolStone.Material(spear.Variant)==ToolStoneMaterial.Quartzite,"Spear retains material provenance");
        var handle=Make(PossessionKind.WoodHandle);state.Items.Add(handle);for(int i=0;i<3;i++)Bladelet();state.Items.Add(Make(PossessionKind.RawhideStrips));
        var knife=Complete(MesolithicCrafting.KnifeRecipe,handle);
        Check(knife.Kind==PossessionKind.HaftedKnife&&!knife.HaftBonded&&(PortableTechnology.Capabilities(knife)&(CraftCapability.Cut|CraftCapability.Scrape))==(CraftCapability.Cut|CraftCapability.Scrape),"Mechanically secured insets make a functional existing knife");
        Check(PortableTechnology.Holds(Make(PossessionKind.KnifeSheath),knife)&&PortableCrafting.Recipe("maintain-"+knife.Kind)!=null,"Inset knife reuses normal sheath and maintenance");
        var dartPoint=Make(PossessionKind.CompositePoint);state.Items.Add(dartPoint);var dartShaft=Make(PossessionKind.DartShaft);state.Items.Add(dartShaft);state.Items.Add(Make(PossessionKind.Cordage));
        Check(Complete("tip-dart",dartShaft).Kind==PossessionKind.SpearDart&&state.Find(dartPoint.Id)==null,"Inset point makes existing spear-thrower ammunition");
        state.Validate();var restored=WorldJson.Read<PlayerInventory>(WorldJson.Write(state));restored.Validate();
        Check(restored.Find(knife.Id)?.Kind==PossessionKind.HaftedKnife&&restored.Find(spear.Id)?.HaftBonded==true,"Finished tool state survives current-version save/load");
        Console.WriteLine("PASS "+checks+" Mesolithic bladelet, composite crafting, material conservation and functional weapon checks");
    }
}
