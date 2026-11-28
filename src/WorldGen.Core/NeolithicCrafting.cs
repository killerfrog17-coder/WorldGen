using System;

namespace WorldGen.Core
{
    public static class NeolithicCrafting
    {
        public const string CleanRecipe="thresh-winnow-grain",GrindRecipe="grind-grain";
        public static readonly PortableItem[] Items={
            new PortableItem{Kind=PossessionKind.GrainHeads,Name="Harvested grain heads",Form=PortableForm.Reed,Width=.16,Height=.34,Depth=.13,Mass=.25,Aliases="grain heads|cereal heads|seed heads"},
            new PortableItem{Kind=PossessionKind.CleanGrain,Name="Clean grain",Form=PortableForm.Food,Width=.10,Height=.09,Depth=.10,Mass=.25,Aliases="grain|clean grain|seed grain"},
            new PortableItem{Kind=PossessionKind.Straw,Name="Crop straw",Form=PortableForm.Reed,Width=.18,Height=.7,Depth=.15,Mass=.4,Aliases="straw|crop straw"}
        };
        public static readonly PortableRecipe[] Recipes={
            new PortableRecipe{Id=CleanRecipe,Name="Thresh and winnow grain heads",Output=PossessionKind.CleanGrain,Primary=new[]{PossessionKind.GrainHeads},Materials=Array.Empty<CraftMaterialNeed>(),Tools=Array.Empty<CraftCapability>(),WorkSeconds=420,Yield=.62,PreserveNutrition=true},
            new PortableRecipe{Id=GrindRecipe,Name="Grind clean grain into meal",Output=PossessionKind.PlantMeal,Primary=new[]{PossessionKind.CleanGrain},Materials=Array.Empty<CraftMaterialNeed>(),Tools=new[]{CraftCapability.GrindingSurface,CraftCapability.Strike},WorkSeconds=420,Yield=.95,PreserveNutrition=true,DistinctTools=true}
        };
        public readonly struct CropSource
        {
            public readonly string Id,Species;public readonly int Family,Morphology;public readonly bool Viable;public readonly double SeasonCentre,SeasonWidth;
            public CropSource(Possession p){Id=p.CropId;Species=p.FoodSpecies;Family=p.CropFamily;Morphology=p.PlantMorphologyCode;Viable=p.PropaguleViable&&!p.Cooked&&!p.Burnt&&!p.Smoked;SeasonCentre=p.PlantSeasonCentre;SeasonWidth=p.PlantSeasonWidth;}
        }
        public static void Finish(Possession output,CropSource source,string recipe)
        {
            output.CropId=source.Id;output.CropFamily=source.Family;
            if(string.IsNullOrEmpty(source.Id)||source.Family==0){if(output.Kind==PossessionKind.CleanGrain){output.FoodKcalPerKg=3400;output.FoodWaterPerKg=.11;output.PropaguleViable=false;}return;}
            output.FoodSpecies=source.Species;output.PlantMorphologyCode=source.Morphology;output.PlantSeasonCentre=source.SeasonCentre;output.PlantSeasonWidth=source.SeasonWidth;
            output.PropaguleViable=output.Kind==PossessionKind.CleanGrain&&source.Viable;
            if(recipe==CleanRecipe){output.FoodKcalPerKg=3400;output.FoodWaterPerKg=.11;output.FoodToxicity=0;output.FoodDelayHours=0;}
            if(output.Kind==PossessionKind.CleanGrain||output.Kind==PossessionKind.PlantMeal||output.Kind==PossessionKind.PlantCake)output.FoodSourceKind=PossessionKind.CleanGrain;
        }
    }
}
