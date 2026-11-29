using System;
using System.Collections.Generic;
using System.Linq;
namespace WorldGen.Core
{
    public readonly struct LaterRecipeStock
    {
        public readonly double Mass;public readonly LaterMetalPiece Metal;
        public LaterRecipeStock(double mass,LaterMetalPiece metal){Mass=mass;Metal=metal;}
    }
    public static class LaterCrafting
    {
        static PortableItem Item(PossessionKind kind,string name,PortableForm form,double kg,double width,double height,double depth,CraftCapability capabilities=0,PossessionPlace? wear=null)
            =>new PortableItem{Kind=kind,Name=name,Aliases="",Form=form,Mass=kg,Width=width,Height=height,Depth=depth,Capability=capabilities,Wear=wear};
        public static readonly PortableItem[] Items={
            Item(PossessionKind.TinOre,"Cassiterite-bearing tin ore",PortableForm.Clay,.5,.08,.07,.07),
            Item(PossessionKind.CrushedTinOre,"Crushed and sorted tin ore",PortableForm.Clay,.5,.1,.04,.1),
            Item(PossessionKind.TinMetal,"Reduced tin metal",PortableForm.Clay,.1,.04,.03,.04),
            Item(PossessionKind.IronOre,"Iron-bearing oxide ore",PortableForm.Clay,1,.1,.08,.09),
            Item(PossessionKind.RoastedIronOre,"Roasted iron ore",PortableForm.Clay,1,.1,.08,.09),
            Item(PossessionKind.IronBloom,"Reduced solid iron bloom",PortableForm.Clay,1,.1,.1,.1),
            Item(PossessionKind.IronBar,"Consolidated wrought iron bar",PortableForm.Shaft,.8,.04,.28,.03),
            Item(PossessionKind.SteelBar,"Carburized steel bar",PortableForm.Shaft,.8,.04,.28,.03),
            Item(PossessionKind.BronzeMetal,"Cast bronze stock",PortableForm.Clay,.25,.06,.04,.05),
            Item(PossessionKind.BronzeAxeHead,"Cast bronze axe head",PortableForm.Chopper,.55,.13,.17,.02,CraftCapability.Cut),
            Item(PossessionKind.BronzeAxe,"Hafted bronze axe",PortableForm.Axe,1,.15,.5,.05,CraftCapability.Chop|CraftCapability.Cut),
            Item(PossessionKind.BronzeSword,"Cast bronze sword",PortableForm.Blade,1.1,.09,.7,.03,CraftCapability.Cut),
            Item(PossessionKind.IronAxeHead,"Forged iron axe head",PortableForm.Chopper,.55,.13,.17,.025,CraftCapability.Cut),
            Item(PossessionKind.IronAxe,"Hafted iron axe",PortableForm.Axe,1,.15,.5,.05,CraftCapability.Chop|CraftCapability.Cut),
            Item(PossessionKind.IronSword,"Forged iron sword",PortableForm.Blade,1.1,.12,.8,.03,CraftCapability.Cut),
            Item(PossessionKind.SteelSword,"Forged steel sword",PortableForm.Blade,1.1,.12,.85,.03,CraftCapability.Cut),
            Item(PossessionKind.IronHammer,"Forged smithing hammer",PortableForm.Chopper,.8,.09,.3,.05,CraftCapability.Strike),
            Item(PossessionKind.IronTongs,"Forged smithing tongs",PortableForm.Frame,.7,.1,.4,.025,CraftCapability.Tongs),
            Item(PossessionKind.IronSaw,"Forged iron saw",PortableForm.Blade,.6,.09,.45,.008,CraftCapability.Saw|CraftCapability.Cut),
            Item(PossessionKind.IronNails,"Forged iron nails",PortableForm.Needle,.15,.06,.1,.03),
            Item(PossessionKind.WoodBoard,"Sawn timber board",PortableForm.Shaft,2,.2,1,.025,CraftCapability.Strike),
            Item(PossessionKind.Spindle,"Whorl spindle",PortableForm.Shaft,.2,.06,.3,.06,CraftCapability.Spin),
            Item(PossessionKind.Loom,"Portable frame loom",PortableForm.Frame,4,.7,1,.2,CraftCapability.Weave),
            Item(PossessionKind.PlantYarn,"Spun plant yarn",PortableForm.Cord,.15,.1,.08,.08),
            Item(PossessionKind.WoolFleece,"Combed animal fleece",PortableForm.Fibre,.4,.2,.25,.2),
            Item(PossessionKind.WoolYarn,"Spun wool yarn",PortableForm.Cord,.15,.1,.08,.08),
            Item(PossessionKind.LinenCloth,"Woven plant linen cloth",PortableForm.Mat,.6,.4,.4,.04),
            Item(PossessionKind.WoolCloth,"Woven wool cloth",PortableForm.Mat,.8,.4,.4,.06),
            Item(PossessionKind.LeatherBellows,"Wood and leather bellows",PortableForm.Pouch,1.5,.25,.45,.18),
            Item(PossessionKind.WoodenTongs,"Bound wooden smithing tongs",PortableForm.Frame,.35,.08,.5,.025,CraftCapability.Tongs),
            Item(PossessionKind.MetalHelmet,"Forged iron helmet",PortableForm.Garment,1.5,.25,.25,.25,wear:PossessionPlace.Head),
            Item(PossessionKind.WoodenShield,"Joined wooden shield",PortableForm.Frame,3,.6,.8,.09)
        };
        static PortableRecipe Recipe(string id,string name,PossessionKind output,PossessionKind[] primary,double seconds,CraftMaterialNeed[] materials=null,CraftCapability[] tools=null,double yield=.95,double minimum=0)
            =>new PortableRecipe{Id=id,Name=name,Output=output,Primary=primary,WorkSeconds=seconds,Materials=materials??Array.Empty<CraftMaterialNeed>(),Tools=tools??Array.Empty<CraftCapability>(),Yield=yield,MinMassKg=minimum};
        public static readonly PortableRecipe[] Recipes={
            Recipe("later-spindle","Carve a whorl spindle",PossessionKind.Spindle,new[]{PossessionKind.Branch,PossessionKind.TrimmedPole},600,tools:new[]{CraftCapability.Cut},minimum:.25),
            Recipe("later-wooden-tongs","Shape and bind wooden tongs",PossessionKind.WoodenTongs,new[]{PossessionKind.Branch,PossessionKind.TrimmedPole},900,new[]{new CraftMaterialNeed(1,PossessionKind.Cordage)},new[]{CraftCapability.Cut},minimum:.4),
            Recipe("later-spin-plant","Spin prepared plant fibres",PossessionKind.PlantYarn,new[]{PossessionKind.PreparedFibre},1800,tools:new[]{CraftCapability.Spin}),
            Recipe("later-comb-fleece","Comb fleece from an animal hide",PossessionKind.WoolFleece,new[]{PossessionKind.RawHide},1200,tools:new[]{CraftCapability.Scrape},yield:.25,minimum:1),
            Recipe("later-spin-wool","Spin combed wool",PossessionKind.WoolYarn,new[]{PossessionKind.WoolFleece},1800,tools:new[]{CraftCapability.Spin}),
            Recipe("later-weave-linen","Weave plant linen cloth on a loom",PossessionKind.LinenCloth,new[]{PossessionKind.PlantYarn},3600,new[]{new CraftMaterialNeed(3,PossessionKind.PlantYarn)},new[]{CraftCapability.Weave}),
            Recipe("later-weave-wool","Weave wool cloth on a loom",PossessionKind.WoolCloth,new[]{PossessionKind.WoolYarn},4200,new[]{new CraftMaterialNeed(4,PossessionKind.WoolYarn)},new[]{CraftCapability.Weave}),
            Recipe("later-saw-board","Saw a board from sound timber",PossessionKind.WoodBoard,new[]{PossessionKind.Branch,PossessionKind.TrimmedPole},2400,tools:new[]{CraftCapability.Saw},yield:.65,minimum:3),
            Recipe("later-frame-loom","Join and string a frame loom",PossessionKind.Loom,new[]{PossessionKind.WoodBoard},3600,new[]{new CraftMaterialNeed(1,PossessionKind.WoodBoard),new CraftMaterialNeed(2,PossessionKind.Cordage)},new[]{CraftCapability.Cut,CraftCapability.Pierce}),
            Recipe("later-simple-loom","Bind a pole frame loom",PossessionKind.Loom,new[]{PossessionKind.TrimmedPole},3600,new[]{new CraftMaterialNeed(2,PossessionKind.TrimmedPole),new CraftMaterialNeed(3,PossessionKind.Cordage)},new[]{CraftCapability.Cut},minimum:1),
            Recipe("later-bellows","Fit leather to wood bellows",PossessionKind.LeatherBellows,new[]{PossessionKind.WorkedHide},2400,new[]{new CraftMaterialNeed(2,PossessionKind.WoodHandle),new CraftMaterialNeed(2,PossessionKind.Cordage)},new[]{CraftCapability.Cut,CraftCapability.Pierce}),
            Recipe("later-crush-tin","Crush and sort cassiterite ore",PossessionKind.CrushedTinOre,new[]{PossessionKind.TinOre},600,tools:new[]{CraftCapability.Strike},yield:1),
            Recipe("later-haft-bronze","Haft a cooled bronze axe head",PossessionKind.BronzeAxe,new[]{PossessionKind.BronzeAxeHead},900,new[]{new CraftMaterialNeed(1,PossessionKind.WoodHandle),new CraftMaterialNeed(2,PossessionKind.Cordage)},new[]{CraftCapability.Cut},yield:1,minimum:.3),
            Recipe("later-haft-iron","Haft a cooled iron axe head",PossessionKind.IronAxe,new[]{PossessionKind.IronAxeHead},900,new[]{new CraftMaterialNeed(1,PossessionKind.WoodHandle),new CraftMaterialNeed(2,PossessionKind.Cordage)},new[]{CraftCapability.Cut},yield:1,minimum:.3),
            Recipe("later-sword-mold","Peck and grind an open sword mold",PossessionKind.StoneCastingMold,new[]{PossessionKind.LargeRock,PossessionKind.SmallRock},7200,tools:new[]{CraftCapability.Strike,CraftCapability.Grind},yield:.85,minimum:3),
            Recipe("later-sew-tunic","Cut and sew a woven tunic",PossessionKind.WovenTunic,new[]{PossessionKind.LinenCloth,PossessionKind.WoolCloth},3600,new[]{new CraftMaterialNeed(1,PossessionKind.PlantYarn,PossessionKind.WoolYarn,PossessionKind.Thread)},new[]{CraftCapability.Cut,CraftCapability.Sew},minimum:.4),
            Recipe("later-sew-trousers","Cut and sew woven trousers",PossessionKind.WovenTrousers,new[]{PossessionKind.LinenCloth,PossessionKind.WoolCloth},3600,new[]{new CraftMaterialNeed(1,PossessionKind.PlantYarn,PossessionKind.WoolYarn,PossessionKind.Thread)},new[]{CraftCapability.Cut,CraftCapability.Sew},minimum:.4),
            Recipe("later-wool-cloak","Sew a wool cloak",PossessionKind.WoolCloak,new[]{PossessionKind.WoolCloth},2400,new[]{new CraftMaterialNeed(1,PossessionKind.WoolCloth),new CraftMaterialNeed(1,PossessionKind.WoolYarn,PossessionKind.Thread)},new[]{CraftCapability.Cut,CraftCapability.Sew},minimum:.4),
            Recipe("later-leather-boots","Cut and sew leather boots",PossessionKind.LeatherBoots,new[]{PossessionKind.WorkedHide},3600,new[]{new CraftMaterialNeed(1,PossessionKind.Thread,PossessionKind.PlantYarn,PossessionKind.SinewCord)},new[]{CraftCapability.Cut,CraftCapability.Sew},minimum:.5),
            Recipe("later-shield","Join a wooden shield with an actual metal boss",PossessionKind.WoodenShield,new[]{PossessionKind.WoodBoard},3600,new[]{new CraftMaterialNeed(1,PossessionKind.WoodBoard),new CraftMaterialNeed(2,PossessionKind.Cordage),new CraftMaterialNeed(1,PossessionKind.RawhideStrips),new CraftMaterialNeed(1,PossessionKind.IronBar,PossessionKind.BronzeMetal)},new[]{CraftCapability.Cut,CraftCapability.Pierce,CraftCapability.Strike},minimum:1)
        };
        public static int Technique(PossessionKind kind)
            =>kind==PossessionKind.Spindle||kind==PossessionKind.PlantYarn?ForagerDevelopment.Spinning:
                kind==PossessionKind.WoolFleece||kind==PossessionKind.WoolYarn?ForagerDevelopment.WoolProcessing:
                kind==PossessionKind.Loom||kind==PossessionKind.LinenCloth||kind==PossessionKind.WoolCloth?ForagerDevelopment.Weaving:
                kind==PossessionKind.TinOre||kind==PossessionKind.CrushedTinOre||kind==PossessionKind.TinMetal?ForagerDevelopment.TinSourcing:
                kind==PossessionKind.BronzeMetal?ForagerDevelopment.BronzeAlloying:
                kind==PossessionKind.BronzeAxeHead||kind==PossessionKind.BronzeAxe||kind==PossessionKind.BronzeSword?ForagerDevelopment.BronzeCasting:
                kind==PossessionKind.LeatherBellows?ForagerDevelopment.Bellows:
                kind==PossessionKind.IronOre||kind==PossessionKind.RoastedIronOre?ForagerDevelopment.IronOrePreparation:
                kind==PossessionKind.IronBloom?ForagerDevelopment.BloomerySmelting:
                kind==PossessionKind.SteelBar||kind==PossessionKind.SteelSword?ForagerDevelopment.CarburizedSteel:
                kind==PossessionKind.IronBar||kind==PossessionKind.IronAxeHead||kind==PossessionKind.IronAxe||kind==PossessionKind.IronSword||kind==PossessionKind.IronHammer||kind==PossessionKind.IronTongs||kind==PossessionKind.IronSaw||kind==PossessionKind.IronNails||kind==PossessionKind.MetalHelmet?ForagerDevelopment.IronForging:
                kind==PossessionKind.MailShirt?ForagerDevelopment.MailArmour:kind==PossessionKind.WoodBoard||kind==PossessionKind.WoodenShield?ForagerDevelopment.SawnBoards:
                kind==PossessionKind.WovenTunic||kind==PossessionKind.WovenTrousers||kind==PossessionKind.WoolCloak?ForagerDevelopment.TailoredClothing:-1;
        public static bool Metal(PossessionKind kind)=>kind==PossessionKind.TinOre||kind==PossessionKind.CrushedTinOre||kind==PossessionKind.TinMetal||kind==PossessionKind.IronOre||kind==PossessionKind.RoastedIronOre||kind==PossessionKind.IronBloom||kind==PossessionKind.BronzeMetal||kind==PossessionKind.BronzeAxeHead||kind==PossessionKind.BronzeAxe||kind==PossessionKind.BronzeSword||kind==PossessionKind.IronAxe||kind==PossessionKind.WoodenShield||LaterMetallurgy.ForgeProduct(kind);
        public static void Initialise(Possession item)
        {
            if(!Metal(item.Kind))return;bool tin=item.Kind==PossessionKind.TinOre||item.Kind==PossessionKind.CrushedTinOre||item.Kind==PossessionKind.TinMetal;
            bool bronze=item.Kind==PossessionKind.BronzeMetal||item.Kind==PossessionKind.BronzeAxeHead||item.Kind==PossessionKind.BronzeAxe||item.Kind==PossessionKind.BronzeSword;
            bool ore=item.Kind==PossessionKind.TinOre||item.Kind==PossessionKind.CrushedTinOre||item.Kind==PossessionKind.IronOre||item.Kind==PossessionKind.RoastedIronOre;
            double metal=item.MassKg*(ore?.45:item.Kind==PossessionKind.WoodenShield?1d/12:item.Kind==PossessionKind.BronzeAxe||item.Kind==PossessionKind.IronAxe?.55:1);
            item.LaterMetal=new LaterMetalPiece{CopperKg=bronze?metal*.9:0,TinKg=tin?metal:bronze?metal*.1:0,IronKg=!tin&&!bronze?metal:0,Ore=ore,Prepared=item.Kind==PossessionKind.CrushedTinOre||item.Kind==PossessionKind.RoastedIronOre,SteelQuality=item.Kind==PossessionKind.SteelBar||item.Kind==PossessionKind.SteelSword?1:0};
        }
        public static string RecipeReason(Possession primary,IEnumerable<Possession> inputs,string id)
        {
            if(!id.StartsWith("later-",StringComparison.Ordinal))return "";
            if(id=="later-crush-tin"&&(primary.LaterMetal==null||!primary.LaterMetal.Ore))return "Use actual tin-bearing ore.";
            if(id=="later-haft-bronze"||id=="later-haft-iron")return primary.LaterMetal==null?"Use an actual metal head.":primary.LaterMetal.TemperatureC>80?"Let the metal head cool before hafting.":"";
            if(id=="later-comb-fleece")
            {string species=(primary.AppearanceSpecies??"").ToLowerInvariant();if(!new[]{"sheep","goat","mouflon","musk","alpaca","llama"}.Any(species.Contains))return "Use a wool-bearing sheep, goat or similar fleece hide.";}
            if(id=="later-sword-mold")
            {var family=ToolStone.Family(primary.Variant);if(family!=RockFamily.Sandstone&&family!=RockFamily.Metamorphic)return "Use suitable sandstone or fine metamorphic stone for the mold.";}
            return "";
        }
        public static LaterRecipeStock Capture(IEnumerable<Possession> inputs)
        {
            double mass=0;LaterMetalPiece metal=null;foreach(var p in inputs){mass+=p.MassKg;if(p.LaterMetal==null)continue;if(metal==null)metal=p.LaterMetal.Copy();else{metal.CopperKg+=p.LaterMetal.CopperKg;metal.TinKg+=p.LaterMetal.TinKg;metal.IronKg+=p.LaterMetal.IronKg;}}
            return new LaterRecipeStock(mass,metal);
        }
        public static void Finish(Possession output,LaterRecipeStock stock,PortableRecipe recipe)
        {
            if(!recipe.Id.StartsWith("later-",StringComparison.Ordinal))return;
            output.MassKg=stock.Mass*recipe.Yield+recipe.WaterLitres;output.LaterMetal=stock.Metal?.Copy();
            if(output.LaterMetal!=null){output.LaterMetal.Scale(recipe.Yield);if(recipe.Id=="later-crush-tin")output.LaterMetal.Prepared=true;}
            if(recipe.Id=="later-sword-mold"){output.CopperMoldShape=CopperProduct.Sword;output.Dried=false;output.DryingSeconds=output.CookingSeconds=0;}
            if(recipe.Output==PossessionKind.LinenCloth||recipe.Output==PossessionKind.WoolCloth||recipe.Output==PossessionKind.PlantYarn||recipe.Output==PossessionKind.WoolYarn)output.Tint=recipe.Output==PossessionKind.WoolCloth||recipe.Output==PossessionKind.WoolYarn?new V(.61,.54,.41):new V(.77,.72,.58);
        }
        public static void Cool(Possession item,double solarDays,double ambient)
        {
            if(item?.LaterMetal==null)return;if(item.ProcessClockSet)item.LaterMetal.TemperatureC=ambient+(item.LaterMetal.TemperatureC-ambient)*Math.Exp(-Math.Max(0,solarDays-item.ProcessSolarDays)*86400/150);
            item.ProcessClockSet=true;item.ProcessSolarDays=solarDays;
        }
        public static void ValidateItem(Possession item)
        {if(Metal(item.Kind)){if(item.LaterMetal==null)throw new ArgumentException("Later metal item has no real material content.");item.LaterMetal.Validate(item.MassKg);}else if(item.LaterMetal!=null)throw new ArgumentException("A non-metal item retains unrelated metal state.");}
    }
}
