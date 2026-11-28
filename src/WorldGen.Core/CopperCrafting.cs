using System;
using System.Collections.Generic;
using System.Linq;

namespace WorldGen.Core
{
    public readonly struct CopperRecipeStock
    {
        public readonly CopperPiece Copper;
        public readonly double MassKg;
        public CopperRecipeStock(CopperPiece copper,double mass){Copper=copper;MassKg=mass;}
    }
    public static class CopperCrafting
    {
        public const string CrushOreRecipe="crush-copper-ore",TemperRecipe="crush-stone-temper",CrucibleRecipe="shape-tempered-crucible",TuyereRecipe="shape-clay-tuyere",MoldRecipe="peck-open-copper-mold",AwlMoldRecipe="peck-awl-mold",AwlRecipe="cold-work-copper-awl",AxeRecipe="haft-copper-axe";
        public const double DrySeconds=86400,FiringSeconds=14400,MoldDrySeconds=3600;
        public static readonly PortableItem[] Items={
            new PortableItem{Kind=PossessionKind.CopperOre,Name="Green copper-bearing ore",Form=PortableForm.Clay,Width=.08,Height=.07,Depth=.065,Mass=.5,Aliases="copper ore|malachite"},
            new PortableItem{Kind=PossessionKind.CrushedCopperOre,Name="Crushed copper ore",Form=PortableForm.Clay,Width=.1,Height=.035,Depth=.1,Mass=.5,Aliases="crushed ore"},
            new PortableItem{Kind=PossessionKind.CopperMetal,Name="Copper metal",Form=PortableForm.Clay,Width=.035,Height=.03,Depth=.03,Mass=.05,Aliases="copper|native copper|copper lump|copper stock"},
            new PortableItem{Kind=PossessionKind.CopperAwl,Name="Copper awl",Form=PortableForm.Needle,Width=.012,Height=.14,Depth=.008,Mass=.04,Capability=CraftCapability.Pierce,Aliases="copper awl"},
            new PortableItem{Kind=PossessionKind.CopperAxeHead,Name="Flat copper axe head",Form=PortableForm.Chopper,Width=.11,Height=.16,Depth=.015,Mass=.5,Capability=CraftCapability.Cut,Aliases="copper head|copper axe head"},
            new PortableItem{Kind=PossessionKind.CopperAxe,Name="Hafted copper axe",Form=PortableForm.Axe,Width=.14,Height=.45,Depth=.045,Mass=.95,Capability=CraftCapability.Chop|CraftCapability.Cut,Aliases="copper axe"},
            new PortableItem{Kind=PossessionKind.StoneTemper,Name="Crushed stone temper",Form=PortableForm.Clay,Width=.1,Height=.06,Depth=.1,Mass=.45,Aliases="temper|stone temper"},
            new PortableItem{Kind=PossessionKind.UnfiredCrucible,Name="Unfired tempered crucible",Form=PortableForm.Pot,Width=.17,Height=.12,Depth=.17,Mass=1.3,Aliases="green crucible|unfired crucible"},
            new PortableItem{Kind=PossessionKind.FiredCrucible,Name="Fired tempered crucible",Form=PortableForm.Pot,Width=.17,Height=.12,Depth=.17,Mass=1.1,Aliases="crucible|fired crucible"},
            new PortableItem{Kind=PossessionKind.UnfiredTuyere,Name="Unfired clay air nozzle",Form=PortableForm.Shaft,Width=.04,Height=.27,Depth=.04,Mass=.35,Aliases="green nozzle|unfired tuyere"},
            new PortableItem{Kind=PossessionKind.FiredTuyere,Name="Fired clay air nozzle",Form=PortableForm.Shaft,Width=.04,Height=.27,Depth=.04,Mass=.3,Aliases="tuyere|air nozzle|fired nozzle"},
            new PortableItem{Kind=PossessionKind.StoneCastingMold,Name="Open stone casting mold",Form=PortableForm.GrindingStone,Width=.28,Height=.065,Depth=.24,Mass=3,Aliases="casting mold|copper mold|stone mold"}
        };
        public static readonly PortableRecipe[] Recipes={
            new PortableRecipe{Id=CrushOreRecipe,Name="Crush and sort copper ore",Output=PossessionKind.CrushedCopperOre,Primary=new[]{PossessionKind.CopperOre},Materials=Array.Empty<CraftMaterialNeed>(),Tools=new[]{CraftCapability.Strike},WorkSeconds=420,Yield=1,MinMassKg=.05},
            new PortableRecipe{Id=TemperRecipe,Name="Crush suitable stone for clay temper",Output=PossessionKind.StoneTemper,Primary=new[]{PossessionKind.SmallRock,PossessionKind.LargeRock},Materials=Array.Empty<CraftMaterialNeed>(),Tools=new[]{CraftCapability.Strike},WorkSeconds=600,Yield=.85,MinMassKg=.45,PreserveTint=true},
            new PortableRecipe{Id=CrucibleRecipe,Name="Form a thick tempered-clay crucible",Output=PossessionKind.UnfiredCrucible,Primary=new[]{PossessionKind.RawClay},Materials=new[]{new CraftMaterialNeed(1,PossessionKind.StoneTemper)},Tools=Array.Empty<CraftCapability>(),WorkSeconds=1200,Yield=.95,WaterLitres=.15,MinMassKg=1},
            new PortableRecipe{Id=TuyereRecipe,Name="Form a tempered-clay air nozzle",Output=PossessionKind.UnfiredTuyere,Primary=new[]{PossessionKind.RawClay},Materials=new[]{new CraftMaterialNeed(1,PossessionKind.StoneTemper)},Tools=Array.Empty<CraftCapability>(),WorkSeconds=900,Yield=.95,WaterLitres=.08,MinMassKg=.3},
            new PortableRecipe{Id=MoldRecipe,Name="Peck a flat axe casting cavity in stone",Output=PossessionKind.StoneCastingMold,Primary=new[]{PossessionKind.SmallRock,PossessionKind.LargeRock},Materials=Array.Empty<CraftMaterialNeed>(),Tools=new[]{CraftCapability.Strike},WorkSeconds=1800,Yield=.9,WholeStone=true,MinMassKg=1.5,MinWidthM=.16,PreserveTint=true},
            new PortableRecipe{Id=AwlMoldRecipe,Name="Peck an awl casting cavity in stone",Output=PossessionKind.StoneCastingMold,Primary=new[]{PossessionKind.SmallRock,PossessionKind.LargeRock},Materials=Array.Empty<CraftMaterialNeed>(),Tools=new[]{CraftCapability.Strike},WorkSeconds=1800,Yield=.9,WholeStone=true,MinMassKg=1.5,MinWidthM=.16,PreserveTint=true},
            new PortableRecipe{Id=AwlRecipe,Name="Cold-work or finish a copper awl",Output=PossessionKind.CopperAwl,Primary=new[]{PossessionKind.CopperMetal,PossessionKind.CopperAwl},Materials=Array.Empty<CraftMaterialNeed>(),Tools=new[]{CraftCapability.Strike},WorkSeconds=600,Yield=1,MinMassKg=.025},
            new PortableRecipe{Id=AxeRecipe,Name="Finish and secure a copper axe head to its handle",Output=PossessionKind.CopperAxe,Primary=new[]{PossessionKind.CopperAxeHead},Materials=new[]{new CraftMaterialNeed(1,PossessionKind.WoodHandle),new CraftMaterialNeed(1,PossessionKind.Cordage,PossessionKind.RawhideStrips,PossessionKind.SinewCord,PossessionKind.CompoundAdhesive)},Tools=new[]{CraftCapability.Cut,CraftCapability.Strike},WorkSeconds=900,Yield=1,MinMassKg=.25}
        };
        public static bool Bearing(PossessionKind kind)=>kind==PossessionKind.CopperOre||kind==PossessionKind.CrushedCopperOre||kind==PossessionKind.CopperMetal||kind==PossessionKind.CopperAwl||kind==PossessionKind.CopperAxeHead||kind==PossessionKind.CopperAxe;
        public static bool Metal(Possession p)=>p?.Copper!=null&&!p.Copper.Ore;
        public static bool GreenGear(Possession p)=>p!=null&&(p.Kind==PossessionKind.UnfiredCrucible||p.Kind==PossessionKind.UnfiredTuyere);
        public static bool CrucibleReady(Possession p)=>p?.Kind==PossessionKind.FiredCrucible&&p.Dried&&p.UseDamage<.8&&p.WaterLitres<=0;
        public static bool NozzleReady(Possession p)=>p?.Kind==PossessionKind.FiredTuyere&&p.Dried&&p.UseDamage<.8;
        public static bool MoldReady(Possession p)=>p?.Kind==PossessionKind.StoneCastingMold&&p.Dried&&p.UseDamage<.8&&p.WaterLitres<=0;
        public static bool MoldReady(Possession p,CopperProduct product)=>MoldReady(p)&&p.CopperMoldShape==product;
        public static int Technique(PossessionKind kind)
            =>kind==PossessionKind.CopperAxe||kind==PossessionKind.CopperAxeHead||kind==PossessionKind.StoneCastingMold?ForagerDevelopment.CopperCasting:
              kind==PossessionKind.CopperOre||kind==PossessionKind.CrushedCopperOre?ForagerDevelopment.CopperSmelting:
              kind==PossessionKind.CopperMetal||kind==PossessionKind.CopperAwl?ForagerDevelopment.NativeCopper:
              Items.Any(i=>i.Kind==kind)?ForagerDevelopment.CharcoalHearths:-1;
        public static Possession CreateMetal(double copperKg,V position,double temperatureC=20)
        {
            if(!double.IsFinite(copperKg)||copperKg<.00001||copperKg>CopperWorking.MaximumChargeKg||!CopperWorking.Temperature(temperatureC))throw new ArgumentException("Invalid recovered copper quantity.");
            var p=PortableTechnology.Create(PossessionKind.CopperMetal,position);Foraging.Resize(p,copperKg);p.Copper=new CopperPiece{CopperKg=copperKg,TemperatureC=temperatureC};return p;
        }
        public static Possession CreateCasting(CopperProduct product,double copperKg,V position,double temperatureC=20)
        {
            if(!Enum.IsDefined(typeof(CopperProduct),product)||!double.IsFinite(copperKg)||copperKg<CopperWorking.MinimumCastingKg(product)||copperKg>CopperWorking.MaximumCastingKg(product)||!CopperWorking.Temperature(temperatureC))throw new ArgumentException("Invalid actual casting mass.");
            var p=PortableTechnology.Create(product==CopperProduct.Awl?PossessionKind.CopperAwl:PossessionKind.CopperAxeHead,position);
            Foraging.Resize(p,copperKg);p.Copper=new CopperPiece{CopperKg=copperKg,TemperatureC=temperatureC};return p;
        }
        public static Possession SplitMetal(Possession stock,double copperKg)
        {
            if(stock?.Kind!=PossessionKind.CopperMetal||stock.Copper==null||stock.Copper.Ore||!double.IsFinite(copperKg)||copperKg<.00001||stock.MassKg-copperKg<.00001)return null;
            stock.Copper.Validate(stock.MassKg);
            if(Math.Abs(stock.Copper.CopperKg-stock.MassKg)>1e-8)return null;
            var output=CreateMetal(copperKg,stock.Position,stock.Copper.TemperatureC);output.Copper=stock.Copper.Copy();output.Copper.CopperKg=copperKg;
            output.MaterialOrigins=stock.MaterialOrigins?.Select(o=>o.Copy()).ToList();output.NaturalId=stock.NaturalId;
            Foraging.Resize(stock,stock.MassKg-copperKg);stock.Copper.CopperKg=stock.MassKg;return output;
        }
        public static void Initialise(Possession p)
        {
            if(p==null)return;
            if(Bearing(p.Kind))
            {
                bool ore=p.Kind==PossessionKind.CopperOre||p.Kind==PossessionKind.CrushedCopperOre;
                p.Copper=new CopperPiece{CopperKg=p.MassKg*(ore?.35:p.Kind==PossessionKind.CopperAxe?.5:1),Ore=ore,Crushed=p.Kind==PossessionKind.CrushedCopperOre};
                p.Tint=ore?new V(.13,.44,.29):new V(.76,.36,.18);
            }
            if(p.Kind==PossessionKind.FiredCrucible||p.Kind==PossessionKind.FiredTuyere){p.Dried=true;p.DryingSeconds=DrySeconds;p.CookingSeconds=FiringSeconds;}
            if(p.Kind==PossessionKind.StoneCastingMold)p.CopperMoldShape=CopperProduct.FlatAxe;
        }
        public static string RecipeReason(Possession primary,IEnumerable<Possession> ingredients,string recipe)
        {
            if(primary==null)return "Choose actual copper or equipment materials.";
            if(recipe==TemperRecipe||recipe==MoldRecipe||recipe==AwlMoldRecipe)
            {
                var family=ToolStone.Family(primary.Variant);
                if(recipe==TemperRecipe&&family!=RockFamily.Granite&&family!=RockFamily.Sandstone)return "Use a sound silicate stone for refractory temper.";
                if((recipe==MoldRecipe||recipe==AwlMoldRecipe)&&family!=RockFamily.Sandstone&&family!=RockFamily.Metamorphic)return "Use suitable sandstone or fine-grained metamorphic stone for the mold.";
            }
            if(recipe==CrucibleRecipe||recipe==TuyereRecipe)
            {
                double temper=ingredients.Where(p=>p.Kind==PossessionKind.StoneTemper).Sum(p=>p.MassKg);
                if(temper<primary.MassKg*.15)return "This clay batch needs at least fifteen percent real crushed-stone temper.";
            }
            if(recipe==CrushOreRecipe&&(primary.Copper==null||!primary.Copper.Ore))return "Use actual copper-bearing ore.";
            if(recipe==AwlRecipe)
            {
                if(primary.Copper==null||primary.Copper.Ore||primary.Copper.Cracked)return "Use sound copper metal, not copper ore.";
                if(primary.Copper.TemperatureC>180)return "Let the copper cool before hammering.";
                if(primary.Copper.CopperKg>.12)return "Split a smaller copper workpiece for an awl.";
                if(primary.Copper.Hardness>.45)return "Anneal this work-hardened copper before shaping the awl.";
            }
            if(recipe==AxeRecipe&&(primary.Copper==null||primary.Copper.Ore||primary.Copper.Cracked||primary.Copper.TemperatureC>180))return "Use a cooled sound copper axe head.";
            return "";
        }
        public static CopperRecipeStock Capture(IEnumerable<Possession> ingredients)
        {
            CopperPiece piece=null;double mass=0;
            foreach(var item in ingredients)
            {
                mass+=item.MassKg;if(item.Copper==null)continue;
                if(piece==null)piece=item.Copper.Copy();else{piece.CopperKg+=item.Copper.CopperKg;piece.Hardness=Math.Max(piece.Hardness,item.Copper.Hardness);piece.Cracked|=item.Copper.Cracked;}
            }
            return new CopperRecipeStock(piece,mass);
        }
        public static void Finish(Possession output,CopperRecipeStock stock,string recipe)
        {
            if(output==null)return;
            if(recipe==CrushOreRecipe||recipe==AwlRecipe||recipe==AxeRecipe)
            {
                output.Copper=stock.Copper?.Copy();output.MassKg=stock.MassKg;
                if(output.Copper==null)throw new ArgumentException("Missing actual copper recipe input.");
                if(recipe==CrushOreRecipe){output.Copper.Ore=true;output.Copper.Crushed=true;}
                else if(recipe==AwlRecipe)CopperWorking.ColdWork(output.Copper,600);
                else if(output.Copper.Hardness<.25)CopperWorking.ColdWork(output.Copper,(.25-output.Copper.Hardness)*1200);
                output.Tint=recipe==CrushOreRecipe?new V(.13,.44,.29):new V(.76,.36,.18);
                // Shape scales from the real charge, never a fixed template
                // mass that could turn a tiny prill into a full-sized tool.
                double nominal=recipe==AwlRecipe?.04:recipe==AxeRecipe?.95:.5,scale=Math.Pow(output.MassKg/nominal,1d/3);
                output.WidthM*=scale;output.HeightM*=scale;output.DepthM*=scale;
                output.CellsWide=Math.Max(1,(int)Math.Ceiling(output.WidthM/.1));output.CellsHigh=Math.Max(1,(int)Math.Ceiling(output.HeightM/.1));
            }
            else if(recipe==CrucibleRecipe||recipe==TuyereRecipe||recipe==MoldRecipe||recipe==AwlMoldRecipe)
            {
                output.Copper=null;output.Dried=false;output.DryingSeconds=output.CookingSeconds=0;
                if(output.Kind==PossessionKind.StoneCastingMold)output.CopperMoldShape=recipe==AwlMoldRecipe?CopperProduct.Awl:CopperProduct.FlatAxe;
            }
        }
        public static void DryGear(Possession p,double seconds,double rain,double humidity)
        {
            bool fired=p?.Kind==PossessionKind.FiredCrucible||p?.Kind==PossessionKind.FiredTuyere;
            if(p==null||!double.IsFinite(seconds)||seconds<=0||!GreenGear(p)&&!fired&&p.Kind!=PossessionKind.StoneCastingMold)return;
            if(rain>.1){p.Dried=false;p.DryingSeconds=0;return;}
            double duration=p.Kind==PossessionKind.StoneCastingMold?MoldDrySeconds:DrySeconds,rate=Math.Max(.15,1-D.Clamp(humidity)*.7);
            p.DryingSeconds=Math.Min(duration,p.DryingSeconds+seconds*rate);if(p.DryingSeconds>=duration)p.Dried=true;
        }
        public static void CatchUpGear(Possession p,double solarDays,double rain,double humidity)
        {
            bool fired=p?.Kind==PossessionKind.FiredCrucible||p?.Kind==PossessionKind.FiredTuyere;
            if(p==null||!double.IsFinite(solarDays)||!GreenGear(p)&&!fired&&p.Kind!=PossessionKind.StoneCastingMold)return;
            if(p.ProcessClockSet)DryGear(p,Math.Max(0,solarDays-p.ProcessSolarDays)*86400,rain,humidity);p.ProcessSolarDays=solarDays;p.ProcessClockSet=true;
        }
        // The existing hot-pit firing dose bootstraps dedicated tempered gear.
        // It is NOT a copper temperature and never smelts ore or melts metal.
        public static void FireGear(Possession p,double hotFiringSeconds)
        {
            if(!GreenGear(p)||!p.Dried||!double.IsFinite(hotFiringSeconds)||hotFiringSeconds<=0)return;
            p.CookingSeconds=Math.Min(FiringSeconds,p.CookingSeconds+hotFiringSeconds);
            if(p.CookingSeconds>=FiringSeconds)p.Kind=p.Kind==PossessionKind.UnfiredCrucible?PossessionKind.FiredCrucible:PossessionKind.FiredTuyere;
        }
        public static void Cool(Possession p,double solarDays,double ambientC)
        {
            if(p?.Copper==null)return;
            if(p.ProcessClockSet)CopperWorking.Anneal(p.Copper,Math.Max(0,solarDays-p.ProcessSolarDays)*86400,ambientC);
            p.ProcessSolarDays=solarDays;p.ProcessClockSet=true;
        }
        public static void ValidateItem(Possession p)
        {
            if(p==null)return;
            if(p.Kind==PossessionKind.StoneCastingMold&&!Enum.IsDefined(typeof(CopperProduct),p.CopperMoldShape))throw new ArgumentException("Invalid prepared copper mold shape.");
            if(Bearing(p.Kind))
            {
                if(p.Copper==null)throw new ArgumentException("Copper-bearing material has no metal ledger.");p.Copper.Validate(p.MassKg);
                bool ore=p.Kind==PossessionKind.CopperOre||p.Kind==PossessionKind.CrushedCopperOre;
                if(p.Copper.Ore!=ore||ore&&p.Copper.Crushed!=(p.Kind==PossessionKind.CrushedCopperOre)||!ore&&p.Kind!=PossessionKind.CopperAxe&&Math.Abs(p.Copper.CopperKg-p.MassKg)>1e-7)throw new ArgumentException("Copper item and actual metal content disagree.");
            }
            bool fired=p.Kind==PossessionKind.FiredCrucible||p.Kind==PossessionKind.FiredTuyere;
            if(GreenGear(p)||fired||p.Kind==PossessionKind.StoneCastingMold)
            {
                double dry=p.Kind==PossessionKind.StoneCastingMold?MoldDrySeconds:DrySeconds;
                if(!CopperWorking.Nonnegative(p.DryingSeconds)||p.DryingSeconds>dry||!CopperWorking.Nonnegative(p.CookingSeconds)||p.CookingSeconds>FiringSeconds||fired&&p.CookingSeconds<FiringSeconds)throw new ArgumentException("Invalid copper-working gear state.");
            }
        }
    }
}
